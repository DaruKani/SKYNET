// From a WindBot output directory in a Visual Studio Developer PowerShell:
// csc /langversion:6 /r:WindBot.exe /out:RikkaChecks.exe <path-to-this-file>
// .\RikkaChecks.exe <absolute-path-to-DeckWorkshop\Data\standard\cards.cdb>
// Synthetic observations only. The server supplies the legal offers in a duel.
using System;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using C = WindBot.Game.AI.Decks.RikkaExecutor.CardId;
using L = YGOSharp.OCGWrapper.Enums.CardLocation;

internal static class RikkaChecks
{
    private static Duel _duel;
    private static GameAI _ai;
    private static int _checks;

    private static void Start()
    {
        _duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1 };
        string[] lines = File.ReadAllLines("Decks/AI_Rikka.ydk");
        var main = lines.TakeWhile(x => x != "#extra").Where(x => x.Length > 0 && char.IsDigit(x[0]))
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        var extra = lines.SkipWhile(x => x != "#extra").Skip(1).TakeWhile(x => x != "!side")
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        if (main.Count != 40 || extra.Count != 15 || main.Concat(extra).Contains(null))
            throw new Exception("Rikka deck mismatch");
        _duel.Fields[0].Init(40, 0, 0);
        _duel.Fields[0].SetInitialDeck(main);
        _duel.Fields[1].Init(40, 0, 1);
        _duel.Fields[0].LifePoints = _duel.Fields[1].LifePoints = 8000;
        foreach (NamedCard card in extra)
            _duel.Fields[0].ExtraDeck.Add(Card(card.Id, L.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), _duel);
        _ai.Executor = new RikkaExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static ClientCard Card(int id, L loc, int player = 0)
    {
        var card = new ClientCard(id, loc, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        foreach (string key in new[] { "Type", "Level", "Attack", "Defense", "Race" })
            typeof(ClientCard).GetProperty(key).SetValue(card, card.Data.GetType().GetProperty(key).GetValue(card.Data));
        return card;
    }

    private static ClientCard Put(int id, L loc, int seq = 0, int player = 0)
    {
        ClientCard card = Card(id, loc, player);
        _duel.AddCard(loc, card, player, seq, card.Position, id);
        return card;
    }

    private static void Link(ClientCard card, int offset = 0)
    {
        _duel.SolvingChainIndex = 0;
        _ai.OnChaining(card, card.Controller);
        _duel.LastChainPlayer = card.Controller;
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
    }

    private static void End()
    {
        _ai.OnChainEnd();
        _duel.SolvingChainIndex = 0;
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.LastChainPlayer = -1;
        _duel.NegatedChainIndexList.Clear();
    }

    private static int Pick(int hint, L location, params int[] ids)
    {
        return _ai.OnSelectCard(ids.Select(id => Card(id, location)).ToList(), 1, 1, hint, false).Single().Id;
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("OK " + name);
        _checks++;
    }

    private static bool Offered(ClientCard card, int index = 0)
    {
        return _ai.OnSelectEffectYn(card, card.Id * 16 + index);
    }

    private static void Droll(bool negated)
    {
        Link(Card(94145021, L.Grave, 1));
        _duel.SolvingChainIndex = 1;
        if (negated)
            _duel.NegatedChainIndexList.Add(1);
        _ai.OnChainSolved(1);
        End();
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args.Single());
        Start();
        Droll(false);
        Check(!Offered(Card(C.Glamour, L.Hand)), "decline Glamour under Droll");
        Check(!Offered(Card(C.Waters, L.Hand)), "decline Waters under Droll");
        Link(Card(C.Konkon, L.SpellZone));
        Check(Pick(HintMsg.Set, L.Deck, C.Glamour, C.Waters, C.Sheet) == C.Sheet, "set Sheet under Droll");
        End();
        Link(Card(C.Petal, L.MonsterZone));
        Check(Pick(0, L.Deck, C.Mudan, C.BlackPrincess) == C.BlackPrincess, "Petal sends Black Princess");
        Check(_ai.OnSelectOption(new[] { 1190, 1191 }) == 1, "Petal uses the offered send option");
        End();
        Start();
        Droll(true);
        Check(Offered(Card(C.Glamour, L.Hand)), "negated Droll keeps Glamour live");
        Start();
        _duel.Player = 1;
        var sheet = Put(C.Sheet, L.SpellZone);
        var foe = Put(C.Petal, L.MonsterZone, 0, 1);
        Check(Offered(sheet), "Sheet before opponent activation");
        Link(foe);
        Check(!Offered(sheet), "do not try to negate a chain with Sheet");
        _duel.ChainTargets.Add(sheet);
        Check(Offered(sheet), "salvage a targeted Sheet");
        _duel.ChainTargets.Clear();
        Put(C.Petal, L.MonsterZone);
        Check(Offered(sheet, 1), "reactive control with tribute available");
        End();
        Start();
        var boss = Put(C.Hyperyton, L.MonsterZone);
        boss.RawOverlays.Add(C.Strenna);
        Put(C.Princess, L.Grave);
        Put(C.Petal, L.Grave);
        Link(Card(C.Primrose, L.MonsterZone));
        Check(!Offered(boss), "reserve Petal and Princess with Strenna attached");
        Put(C.Mudan, L.Grave);
        Check(Offered(boss), "attach spent Mudan");
        End();
        _duel.Player = 1;
        Link(Card(C.Mudan, L.MonsterZone, 1));
        Check(Offered(boss, 1), "respond to an opponent with Hyperyton");
        Check(Offered(Card(C.Princess, L.Grave), 1), "Princess response available");
        End();
        Start();
        var primrose = Put(C.Primrose, L.MonsterZone);
        typeof(ClientCard).GetProperty("Level").SetValue(primrose, 4);
        Put(C.Mudan, L.MonsterZone, 1);
        Check(!Offered(primrose, 1), "do not change levels prematurely");
        Put(C.Hyperyton, L.MonsterZone, 2);
        Check(Offered(primrose, 1), "restore Primrose to six");
        Link(primrose, 1);
        Check(_ai.OnSelectOption(new[] { C.Primrose * 16 + 4, C.Primrose * 16 + 3 }) == 1, "raise level with reversed options");
        End();
        Start();
        Put(C.SacredStrenna, L.MonsterZone);
        Put(C.Primrose, L.MonsterZone, 1);
        Put(C.BlackPrincess, L.MonsterZone, 2);
        Check(Offered(Card(C.Hellebore, L.Grave), 1), "revival fallback after failed level change");
        Console.WriteLine("Passed " + _checks);
    }
}
