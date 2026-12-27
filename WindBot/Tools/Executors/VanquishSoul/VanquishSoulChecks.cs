using System;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using Id = WindBot.Game.AI.Decks.VanquishSoulExecutor.CardId;

internal static class VanquishSoulChecks
{
    private const int Droll = 94145021;
    private static int passed;

    private static void Check(bool success, string detail)
    {
        if (!success) throw new InvalidOperationException(detail);
        passed++;
    }

    private sealed class Fixture
    {
        internal readonly Duel Duel = new Duel { Turn = 3, Player = 0, Phase = DuelPhase.Main1 };
        internal readonly GameAI AI;

        internal Fixture()
        {
            Duel.Fields[0].Init(40, 0, 0);
            Duel.Fields[1].Init(40, 0, 1);
            Duel.Fields[0].LifePoints = Duel.Fields[1].LifePoints = 8000;
            AI = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "VanquishSoul" }), Duel);
            AI.Executor = new VanquishSoulExecutor(AI, Duel);
            AI.OnNewTurn();
            AI.OnNewPhase();
        }

        internal ClientCard Put(int id, CardLocation location, int sequence = 0, int player = 0)
        {
            var card = new ClientCard(id, location, sequence, (int)CardPosition.FaceUpAttack);
            foreach (string field in new[] { "Type", "Level", "Attack", "Defense", "Attribute", "Race" })
                typeof(ClientCard).GetProperty(field).SetValue(card, card.Data.GetType().GetProperty(field).GetValue(card.Data));
            Duel.AddCard(location, card, player, sequence, card.Position, id);
            return card;
        }

        internal void OpponentLink(ClientCard source, ClientCard target = null)
        {
            AI.OnChaining(source, 1);
            Duel.LastChainPlayer = 1;
            Duel.CurrentChain.Add(source);
            var link = new ChainInfo(source, 1, source.Id * 16);
            Duel.CurrentChainInfo.Add(link);
            if (target == null) return;
            link.Targets.Add(target);
            Duel.LastChainTargets.Add(target);
            Duel.ChainTargets.Add(target);
        }

        internal int Offer(ClientCard card, params int[] offsets)
        {
            return AI.OnSelectChain(Enumerable.Repeat(card, offsets.Length).ToArray(),
                offsets.Select(i => card.Id * 16 + i).ToArray(), new bool[offsets.Length]);
        }

        internal void ResolveDroll(bool negated)
        {
            OpponentLink(Put(Droll, CardLocation.Grave, player: 1));
            Duel.SolvingChainIndex = 1;
            if (negated) Duel.NegatedChainIndexList.Add(1);
            AI.OnChainSolved(1);
            AI.OnChainEnd();
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.NegatedChainIndexList.Clear();
            Duel.SolvingChainIndex = 0;
            Duel.LastChainPlayer = -1;
        }
    }

    private static void Dodge(int id, bool reverse, bool offered)
    {
        var f = new Fixture();
        var razen = f.Put(Id.Razen, CardLocation.MonsterZone);
        var mad = f.Put(Id.Mad, CardLocation.MonsterZone, 1);
        var hand = f.Put(id, CardLocation.Hand);
        f.OpponentLink(f.Put(Id.InfiniteImpermanence, CardLocation.SpellZone, player: 1), mad);
        Check(f.Offer(hand, 0) == 0, "Missed response with " + hand.Name);
        var cards = !offered ? new[] { razen } : reverse ? new[] { mad, razen } : new[] { razen, mad };
        var pick = f.AI.OnSelectCard(cards, 1, 1, HintMsg.ReturnToHand, false);
        Check(pick.Count == 1 && pick[0] == (offered ? mad : razen), "Wrong tag-out target for " + hand.Name);
        Check(!f.AI.HaveSelectedCards(), "Tag-out left a stale selection");
    }

    private static void Borger(bool negated)
    {
        var f = new Fixture();
        var borger = f.Put(Id.Borger, CardLocation.MonsterZone);
        f.Put(Id.Crow, CardLocation.Hand);
        f.Put(Id.Razen, CardLocation.Hand);
        f.Put(Id.Pantera, CardLocation.Hand);
        f.ResolveDroll(negated);
        if (negated)
            Check(f.Offer(borger, 2, 1) == 1, "Negated Droll displaced a live draw");
        else
        {
            Check(f.Offer(borger, 2) == 0, "Missed damage under Droll with DARK in hand");
            f.Duel.Turn++;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            Check(f.Offer(borger, 2, 1) == 1, "Draw lock outlasted the turn");
        }
    }

    public static void Main(string[] args)
    {
        WindBot.Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        foreach (int id in new[] { Id.Borger, Id.Caesar })
        {
            Dodge(id, false, true);
            Dodge(id, true, true);
            Dodge(id, false, false);
        }
        Borger(false);
        Borger(true);
        Console.WriteLine("PASS " + passed + " Vanquish Soul checks.");
    }
}
