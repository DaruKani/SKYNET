// Run with check_executor_scenarios.py --deck SacredBeastFiendsmith.
using System;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using C = WindBot.Game.AI.Decks.SacredBeastFiendsmithExecutor.CardId;

internal static class SacredBeastFiendsmithChecks
{
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
        Console.WriteLine("OK " + message);
    }

    private static ClientCard Card(int id, CardLocation location, int controller)
    {
        return new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = controller };
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args.Single());
        var duel = new Duel { Turn = 2, Player = 1, Phase = DuelPhase.Main1 };
        duel.Fields[0].Init(40, 0, 0);
        duel.Fields[1].Init(40, 0, 1);
        var ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), duel);
        ai.Executor = new SacredBeastFiendsmithExecutor(ai, duel);
        ai.OnNewTurn();
        ai.OnNewPhase();
        var fallen = Card(C.Varudras, CardLocation.Grave, 0);
        int description = C.Varudras * 16;
        Check(!ai.OnSelectEffectYn(fallen, description + 2), "Decline destruction on an empty opposing field");
        Check(!ai.Executor.OnSelectYesNo(description + 3), "Keep material when only friendly cards remain");
        var enemy = Card(C.Paradise, CardLocation.SpellZone, 1);
        duel.AddCard(enemy.Location, enemy, 1, 0, enemy.Position, enemy.Id);
        Check(ai.OnSelectEffectYn(fallen, description + 2), "Use the destruction trigger on the opposing turn");
        Check(ai.Executor.OnSelectYesNo(description + 3), "Detach to remove an opposing spell");

        var boss = Card(C.Varudras, CardLocation.MonsterZone, 0);
        duel.AddCard(boss.Location, boss, 0, 0, boss.Position, boss.Id);
        ai.OnChaining(boss, 0);
        duel.LastChainPlayer = 0;
        duel.CurrentChain.Add(boss);
        duel.CurrentChainInfo.Add(new ChainInfo(boss, 0, description + 1));
        duel.SolvingChainIndex = 1;
        foreach (var offered in new[] { new[] { boss, enemy }, new[] { enemy, boss } })
        {
            Check(ai.OnSelectCard(offered.ToList(), 1, 1, 0, false).Single() == enemy,
                "Choose the opposing spell without a hint in either offer order");
        }
        var material = Card(C.Uria, CardLocation.Overlay, 0);
        Check(ai.OnSelectCard(new[] { material }.ToList(), 1, 1, 0, false).Single() == material,
            "Leave the detach prompt alone");

        foreach (int id in new[] { C.HarpiesFeatherDuster, 58570206 })
        {
            var spell = Card(id, CardLocation.SpellZone, 1);
            duel.Fields[1].SpellZone[0] = spell;
            duel.CurrentChainInfo.Clear();
            duel.CurrentChainInfo.Add(new ChainInfo(spell, 1, 0));
            duel.CurrentChainInfo.Add(new ChainInfo(boss, 0, description + 1));
            duel.SolvingChainIndex = 2;
            Check(!ai.Executor.OnSelectYesNo(description + 3), "Exclude a negated activation still in the zone");
            duel.Fields[1].SpellZone[1] = enemy;
            Check(ai.Executor.OnSelectYesNo(description + 3), "Keep a separate opposing spell eligible");
            duel.Fields[1].SpellZone[1] = null;
            duel.Fields[1].MonsterZone[0] = Card(C.Martyr, CardLocation.MonsterZone, 1);
            Check(ai.Executor.OnSelectYesNo(description + 3), "Keep an opposing monster eligible");
            duel.Fields[1].MonsterZone[0] = null;
        }
    }
}
