// These are synthetic decisions and prompt checks. They do not execute Lua.
// In a VS Developer PowerShell from the repository root, with an isolated WindBot build in $bin:
// $db = (Resolve-Path DeckWorkshop/Data/standard/cards.cdb).Path
// csc /nologo /langversion:6 /platform:x64 "/r:$bin/WindBot.exe" "/out:$bin/YummyChecks.exe" WindBot/Tools/Executors/Yummy/YummyChecks.cs
// Push-Location $bin
// try { & .\YummyChecks.exe $db } finally { Pop-Location }
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

internal static class YummyChecks
{
    private const int Cupsy = 31425736, Cooky = 68810435, Marshmao = 10966439;
    private const int CupsyWay = 31603289, CookyWay = 67098897, LollipoWay = 93192592;
    private const int Snatchy = 30581601, Mignon = 66975205, Surprise = 29369059, Assist = 86762958;
    private const int Marcher = 81846453, Sorrowcat = 46057733, Gravity = 23656668, Herald = 79606837;
    private const int Elf = 27381364, Masquerena = 65741786, LittleKnight = 29301450;
    private const int Drones = 52340444, Token = 52340445, Kagari = 63288573;
    private static Duel duel;
    private static GameAI ai;
    private static ClientField bot;
    private static int checkedCount;

    private static void Check(bool success, string name)
    {
        if (!success)
            throw new InvalidOperationException(name + " failed, last decision " + ai.LastDecisionSource);
        checkedCount++;
    }

    private static ClientCard Card(int id, CardLocation location, int player = 0, bool disabled = false)
    {
        var card = new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        if (card.Data == null || location != CardLocation.MonsterZone)
            return card;
        var data = card.Data;
        using (var stream = new MemoryStream())
        {
            var writer = new BinaryWriter(stream);
            writer.Write((int)(Query.Type | Query.Level | Query.Attribute | Query.Race | Query.Attack | Query.Status | Query.Link));
            writer.Write(data.Type);
            writer.Write(data.HasType(CardType.Link) ? 0 : data.Level);
            writer.Write(data.Attribute);
            writer.Write(data.Race);
            writer.Write(data.Attack);
            writer.Write(disabled ? 1 : 0);
            writer.Write(data.HasType(CardType.Link) ? data.Level : 0);
            writer.Write(data.LinkMarker);
            stream.Position = 0;
            card.Update(new BinaryReader(stream), duel);
        }
        return card;
    }

    private static void Start(params int[] monsters)
    {
        duel = new Duel { Turn = 1, Phase = DuelPhase.Main1, Player = 0 };
        bot = duel.Fields[0];
        bot.Init(0, 0, 0);
        duel.Fields[1].Init(0, 0, 1);
        duel.Fields[1].LifePoints = bot.LifePoints = 8000;
        var deck = File.ReadAllLines("Decks/AI_Yummy.ydk");
        bot.SetInitialDeck(deck.SkipWhile(s => s != "#main").Skip(1).TakeWhile(s => s != "#extra")
            .Select(s => NamedCard.Get(int.Parse(s))));
        foreach (var id in deck.SkipWhile(s => s != "#extra").Skip(1).TakeWhile(s => s != "!side"))
            bot.ExtraDeck.Add(Card(int.Parse(id), CardLocation.Extra));
        for (int i = 0; i < monsters.Length; i++)
        {
            bot.MonsterZone[i] = Card(monsters[i], CardLocation.MonsterZone);
            bot.MonsterZone[i].Sequence = i;
        }
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), duel);
        ai.Executor = new YummyExecutor(ai, duel);
        ai.OnNewTurn();
    }

    private static void Chain(ClientCard card, int offset)
    {
        ai.OnChaining(card, card.Controller);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
        duel.LastChainPlayer = card.Controller;
    }

    private static void Finish(bool negated = false)
    {
        duel.SolvingChainIndex = 1;
        if (negated)
            duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(1);
        ai.OnChainEnd();
        duel.SolvingChainIndex = 0;
        duel.LastChainPlayer = -1;
        duel.NegatedChainIndexList.Clear();
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
    }

    private static IList<ClientCard> Select(int hint, int min, int max, params ClientCard[] cards)
    {
        var picks = ai.OnSelectCard(cards, min, max, hint, false);
        Check(picks.Count >= min && picks.Count <= max && picks.Distinct().Count() == picks.Count
            && picks.All(c => cards.Contains(c)), "selection bounds");
        return picks;
    }

    private static int Special(params int[] offers)
    {
        var main = duel.MainPhase = new MainPhase { CanEndPhase = true };
        foreach (var id in offers)
        {
            var card = bot.ExtraDeck.First(c => c.Id == id);
            card.ActionIndex[1] = main.SpecialSummonableCards.Count;
            main.SpecialSummonableCards.Add(card);
        }
        var result = ai.OnSelectIdleCmd(main);
        return result.Action == MainPhaseAction.MainAction.SpSummon ? offers[result.Index] : 0;
    }

    private static bool Accept(ClientCard card, int offset)
    {
        return ai.OnSelectChain(new[] { card }, new[] { card.Id * 16 + offset }, new[] { false }) == 0;
    }

    private static void Search()
    {
        Start(CupsyWay);
        Chain(Card(Cupsy, CardLocation.MonsterZone), 1);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Cooky, CardLocation.Deck), Card(Surprise, CardLocation.Deck))[0].Id == Surprise,
            "Cupsy finds Surprise");
        Finish();
        Chain(bot.MonsterZone[0], 0);
        Chain(Card(14558127, CardLocation.Grave, 1), 0);
        duel.SolvingChainIndex = 1;
        var offered = new[] { Cupsy, Marshmao, Marshmao, Cooky, Cooky }.Select(id => Card(id, CardLocation.Deck)).ToArray();
        var pair = Select(HintMsg.AddToHand, 2, 2, offered);
        Check(pair.Any(c => c.Id == Cooky) && pair.Any(c => c.Id == Marshmao), "Cupsy Way takes distinct extenders");
        foreach (var id in new[] { Surprise, Cooky, Marshmao })
            bot.Hand.Add(Card(id, CardLocation.Hand));
        Check(Select(HintMsg.Discard, 1, 1, bot.Hand.ToArray())[0].Id == Marshmao, "lone Cupsy keeps Cooky and Surprise");
        bot.Hand.Add(Card(Drones, CardLocation.Hand));
        Check(Select(HintMsg.Discard, 1, 1, bot.Hand.ToArray())[0].Id == Drones, "extended Cupsy preserves both summons");
        Start(CupsyWay);
        Chain(bot.MonsterZone[0], 0);
        duel.SolvingChainIndex = 1;
        pair = Select(HintMsg.AddToHand, 2, 2, offered);
        Check(pair.Any(c => c.Id == Cupsy) && pair.Any(c => c.Id == Marshmao), "Cooky start finds Cupsy and Marshmao");
        Check(Select(HintMsg.AddToHand, 2, 2, offered[3], offered[4]).Count == 2, "forced duplicate names");
    }

    private static void Routes()
    {
        Start(Snatchy, Cupsy);
        Check(Special(CookyWay, LollipoWay, CupsyWay) == CupsyWay, "Cupsy Way priority");
        Start(CupsyWay, Cooky);
        Check(Special(Elf, Marcher, Snatchy) == Snatchy, "one-card branch");
        Check(Select(HintMsg.LinkMaterial, 1, 1, bot.MonsterZone[1], bot.MonsterZone[0])[0].Id == CupsyWay, "keep Cooky");
        Start(LollipoWay);
        Chain(bot.MonsterZone[0], 0);
        duel.SolvingChainIndex = 1;
        var pair = Select(HintMsg.SpSummon, 2, 2, Card(Snatchy, CardLocation.Grave), Card(Cooky, CardLocation.Grave),
            Card(Cupsy, CardLocation.Grave), Card(Marshmao, CardLocation.Grave));
        Check(pair.Any(c => c.Id == Cupsy) && pair.Any(c => c.Id == Marshmao), "Lollipo revives correct materials");
        Start(CupsyWay, Marshmao, Cooky);
        Check(Special(Snatchy, Elf, Herald, Marcher) == Marcher, "Cupsy extended branch");
        Check(Select(HintMsg.SynchroMaterial, 1, 1, bot.MonsterZone[1], bot.MonsterZone[2])[0].Id == Cooky, "save Marshmao");
        Start(CupsyWay, Marshmao, Cupsy);
        bot.SpellZone[5] = Card(Mignon, CardLocation.SpellZone);
        Check(Special(Marcher, Elf) == Elf, "Cooky extends through Elf");
        Check(Select(HintMsg.LinkMaterial, 2, 2, bot.GetMonsters().ToArray()).All(c => c.Id != Cupsy), "leave Cupsy");
        Start(Kagari, Token);
        Check(Special(CookyWay, CupsyWay) == CupsyWay, "Kagari plus token");
        Start(CupsyWay, Marshmao, Cupsy);
        bot.Graveyard.Add(Card(Kagari, CardLocation.Grave));
        Check(Special(Elf, Marcher) == Marcher, "Striker extends through Marcher");
        Start(CupsyWay, Marshmao, Cupsy);
        bot.Graveyard.Add(Card(Snatchy, CardLocation.Grave));
        bot.Hand.Add(Card(Surprise, CardLocation.Hand));
        Check(Special(Marcher, Sorrowcat) == Sorrowcat, "Sorrowcat after Mignon loss");
        Check(ai.OnSelectPlace(Sorrowcat, 1, Zones.z2 | Zones.z6) == Zones.z6, "reserve extra zone for Gravity");
        Start(Sorrowcat, Marshmao);
        bot.MonsterZone[5] = bot.MonsterZone[0];
        bot.MonsterZone[5].Sequence = 5;
        bot.MonsterZone[0] = null;
        bot.Graveyard.Add(Card(CupsyWay, CardLocation.Grave));
        Check(Special(Herald, Gravity) == Gravity, "Gravity before Herald");
        Start(Marcher, CupsyWay, Marshmao);
        Check(Special(Snatchy, Herald) == Herald, "Herald after Marcher");
        Check(Select(HintMsg.SynchroMaterial, 2, 2, bot.GetMonsters().ToArray()).All(c => c.Id != CupsyWay), "save revived Way");
        Start(Herald, LollipoWay, Marshmao, Elf);
        Check(Special(LittleKnight, Masquerena) == Masquerena, "I:P finish");
        Check(Select(HintMsg.LinkMaterial, 2, 2, bot.GetMonsters().ToArray()).All(c => c.Id != Herald && c.Id != Elf),
            "preserve Herald and Elf");
    }

    private static void Interruptions()
    {
        Start(Snatchy);
        Check(Special(CupsyWay, LollipoWay) == 0 && !ai.HaveSelectedCards(), "lost non-Tuner, no stale selections");
        Start(Snatchy, Cooky);
        Chain(Card(94145021, CardLocation.Grave, 1), 0);
        Finish();
        Check(Special(CupsyWay, LollipoWay) == LollipoWay, "Droll diverts search");
        ai.OnNewTurn();
        Check(Special(CupsyWay, LollipoWay) == CupsyWay, "Droll retires");
        Start(Snatchy, Cooky);
        Chain(Card(94145021, CardLocation.Grave, 1), 0);
        Finish(true);
        Check(Special(CupsyWay, LollipoWay) == CupsyWay, "negated Droll does not divert");
        Start(CupsyWay);
        Check(!Accept(Card(CupsyWay, CardLocation.MonsterZone, 0, true), 0), "disabled search declined");
        Check(!Accept(bot.MonsterZone[0], 1), "no tag without opposing chain");
        bot.Graveyard.Add(Card(Cooky, CardLocation.Grave));
        Chain(Card(10045474, CardLocation.SpellZone, 1), 0);
        duel.LastChainTargets.Add(bot.MonsterZone[0]);
        Check(Accept(bot.MonsterZone[0], 1), "escape targeted negation");
        Start(Herald, CupsyWay);
        bot.Graveyard.Add(Card(Marshmao, CardLocation.Grave));
        var surprise = Card(Surprise, CardLocation.Hand);
        Check(Accept(surprise, 0), "revive Marshmao after Herald");
        Chain(surprise, 0);
        Check(ai.OnSelectOption(new[] { Surprise * 16 + 3, Surprise * 16 + 2 }) == 1, "offered revive option index");
        Finish(true);
        Check(!Accept(surprise, 0), "spent revival after negation");
        ai.OnNewTurn();
        Check(Accept(surprise, 0), "revive reset");
        Start(LollipoWay);
        duel.Player = 1;
        duel.Fields[1].MonsterZone[0] = Card(79606837, CardLocation.MonsterZone, 1);
        Chain(bot.MonsterZone[0], 1);
        duel.SolvingChainIndex = 1;
        var pair = Select(HintMsg.SpSummon, 1, 2, Card(Cupsy, CardLocation.Grave), Card(Cooky, CardLocation.Grave),
            Card(Snatchy, CardLocation.Grave), Card(Marshmao, CardLocation.Grave));
        Check(pair.Any(c => c.Id == Cooky) && pair.Any(c => c.Id == Marshmao), "live disruption pair");
        Finish();
        Chain(Card(Marshmao, CardLocation.MonsterZone), 1);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.ToField, 1, 1, Card(Mignon, CardLocation.Deck), Card(Assist, CardLocation.Deck))[0].Id == Assist,
            "Marshmao places Assist");
        Start(Cooky, Marshmao);
        duel.Player = 1;
        duel.Fields[1].MonsterZone[0] = Card(Herald, CardLocation.MonsterZone, 1);
        duel.Fields[1].SpellZone[0] = new ClientCard(0, CardLocation.SpellZone, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
        Check(Accept(surprise, 0), "two opponent cards including unknown back row");
        Chain(surprise, 0);
        Check(ai.OnSelectOption(new[] { Surprise * 16 + 2, Surprise * 16 + 1 }) == 1, "bounce option index");
        Check(Select(HintMsg.ReturnToHand, 2, 2, duel.Fields[1].MonsterZone[0], duel.Fields[1].SpellZone[0]).Count == 2, "bounce targets");
    }

    private static void Recovery()
    {
        Start();
        Check(Accept(Card(Drones, CardLocation.Hand), 0), "open with Hornet Drones");
        Start(Token);
        Check(Special(Kagari) == Kagari, "token to Kagari");
        Start(Kagari);
        bot.Graveyard.Add(Card(Drones, CardLocation.Grave));
        Check(Accept(bot.MonsterZone[0], 0), "Kagari recovers Drones");
        Chain(bot.MonsterZone[0], 0);
        Check(Select(HintMsg.AddToHand, 1, 1, Card(63166095, CardLocation.Grave), bot.Graveyard[0])[0].Id == Drones,
            "replay Drones before Engage");
        Start(Snatchy);
        bot.Graveyard.Add(Card(Cupsy, CardLocation.Grave));
        var mignon = Card(Mignon, CardLocation.SpellZone);
        Check(Accept(mignon, 1), "Mignon revives a Level 1");
        Chain(mignon, 1);
        Check(Select(HintMsg.SpSummon, 1, 1, Card(Cooky, CardLocation.Grave), bot.Graveyard[0])[0].Id == Cupsy,
            "Mignon prefers Cupsy");
        Finish(true);
        Check(Accept(Card(Surprise, CardLocation.Hand), 0), "Surprise replaces lost Mignon");
        Start(Elf, Herald);
        bot.Graveyard.Add(Card(LollipoWay, CardLocation.Grave));
        Check(Accept(bot.MonsterZone[0], 0), "Elf revives Way");
        Chain(bot.MonsterZone[0], 0);
        Check(Select(HintMsg.SpSummon, 1, 1, Card(CupsyWay, CardLocation.Grave), bot.Graveyard[0])[0].Id == LollipoWay,
            "Elf restores Lollipo's live trigger");
        Start(CupsyWay, Cooky);
        Chain(bot.MonsterZone[0], 0);
        Finish(true);
        Check(Special(Snatchy) == Snatchy, "negated Cupsy Way still links away");
        ai.CleanSelectMaterials();
        bot.MonsterZone[0] = Card(Snatchy, CardLocation.MonsterZone);
        Check(Special(CupsyWay, LollipoWay) == LollipoWay, "Ash spent the first search");
        Start();
        var surprise = Card(Surprise, CardLocation.SpellZone);
        bot.SpellZone[5] = mignon;
        Chain(Card(5318639, CardLocation.SpellZone, 1), 0);
        duel.LastChainTargets.Add(mignon);
        Check(Accept(surprise, 0), "rescue targeted field spell");
        Chain(surprise, 0);
        Check(ai.OnSelectOption(new[] { Surprise * 16 + 2, Surprise * 16 + 3 }) == 1, "field option index");
        duel.SolvingChainIndex = 2;
        Check(Select(HintMsg.ReturnToHand, 1, 1, Card(Mignon, CardLocation.Grave), mignon)[0] == mignon, "protect field copy");
        Start();
        Check(!Accept(Card(Mignon, CardLocation.Grave), 2), "do not recycle live material");
        var banished = Card(Cupsy, CardLocation.Removed);
        var other = Card(Marshmao, CardLocation.Removed);
        bot.Banished.Add(banished);
        bot.Banished.Add(other);
        Check(Accept(Card(Mignon, CardLocation.Grave), 2), "recycle banished names");
        Chain(Card(Mignon, CardLocation.Grave), 2);
        Check(Select(HintMsg.ToDeck, 2, 2, Card(LollipoWay, CardLocation.Grave), banished, other)
            .All(c => c.Location == CardLocation.Removed), "leave Elf target in grave");
        Start(Elf, Herald, Masquerena);
        duel.Player = 1;
        Check(!Accept(bot.MonsterZone[2], 0), "hold I:P without a target");
        duel.Fields[1].MonsterZone[0] = Card(Marcher, CardLocation.MonsterZone, 1);
        Check(Accept(bot.MonsterZone[2], 0), "I:P against a monster");
        Chain(bot.MonsterZone[2], 0);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.SpSummon, 1, 1, Card(Elf, CardLocation.Extra), Card(LittleKnight, CardLocation.Extra))[0].Id == LittleKnight,
            "I:P selects S:P");
        Check(Select(HintMsg.LinkMaterial, 1, 1, bot.MonsterZone[1], bot.MonsterZone[0])[0].Id == Elf,
            "I:P leaves Herald");
        Start(CookyWay);
        Check(!Accept(bot.MonsterZone[0], 0), "do not flip own monsters");
        var threat = duel.Fields[1].MonsterZone[0] = Card(Marcher, CardLocation.MonsterZone, 1);
        Check(Accept(bot.MonsterZone[0], 0), "Cooky Way can flip");
        Chain(bot.MonsterZone[0], 0);
        var targets = Select(HintMsg.PosChange, 1, 2, bot.MonsterZone[0], threat);
        Check(targets.Count == 1 && targets[0] == threat, "only flip opponent");
        Start(Herald);
        Chain(Card(Cupsy, CardLocation.MonsterZone), 1);
        Check(!Accept(bot.MonsterZone[0], 0), "preserve own search");
        Chain(Card(14558127, CardLocation.Grave, 1), 0);
        Check(Accept(bot.MonsterZone[0], 0), "Herald answers opposing Ash");
    }

    private static MainPhase Idle(bool battle = false)
    {
        return duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = battle };
    }

    private static void ArenaDecisions()
    {
        // A fast-effect window arrives before the first idle Mignon offer.
        Start(Snatchy);
        var mignon = bot.SpellZone[5] = Card(Mignon, CardLocation.SpellZone);
        bot.Graveyard.Add(Card(Cooky, CardLocation.Grave));
        var surprise = Card(Surprise, CardLocation.Hand);
        bot.Hand.Add(surprise);
        Check(ai.OnSelectChain(new[] { surprise }, new[] { Surprise * 16 }, new[] { false }, 32768) < 0,
            "wait through the field-placement window");
        var main = Idle();
        foreach (var card in new[] { surprise, mignon })
        {
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(card);
            main.ActivableDescs.Add(card.Id * 16 + (card == mignon ? 1 : 0));
        }
        var choice = ai.OnSelectIdleCmd(main);
        Check(choice.Action == MainPhaseAction.MainAction.Activate && choice.Index == 1, "Mignon before Surprise");
        Chain(mignon, 1);
        Finish(true);
        Check(Accept(surprise, 0), "idle recovery after Mignon is negated");

        Start(Herald, CupsyWay);
        bot.Graveyard.Add(Card(Marshmao, CardLocation.Grave));
        var spare = Card(4215180, CardLocation.Hand);
        bot.Hand.Add(spare);
        main = Idle();
        main.SpecialSummonableCards.Add(spare);
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon, "post-Herald extension");
        bot.Hand.Add(surprise);
        main.ActivableIndexes.Add(0);
        main.ActivableCards.Add(surprise);
        main.ActivableDescs.Add(Surprise * 16);
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate, "save spare if Marshmao is live");

        Start(Herald, LollipoWay, Cupsy, Snatchy);
        bot.Graveyard.Add(Card(Marshmao, CardLocation.Grave));
        Check(Special(CookyWay, Elf) == Elf, "Striker line saves Snatchy and makes Elf before Surprise");
        Start(Herald, Elf, LollipoWay, Marshmao, Snatchy);
        bot.Graveyard.Add(Card(Cupsy, CardLocation.Grave));
        Chain(Card(CupsyWay, CardLocation.MonsterZone), 0);
        Finish();
        Check(Special(CookyWay, Masquerena) == Masquerena, "I:P before an empty-board Cooky Way");
        Check(Select(HintMsg.LinkMaterial, 2, 2, bot.GetMonsters().ToArray()).All(c => c.IsCode(Marshmao, LollipoWay)),
            "I:P leaves Snatchy as a Quick Synchro");

        Start(Masquerena, Elf, Marshmao, Cupsy);
        duel.Player = 1;
        var duster = duel.Fields[1].SpellZone[0] = Card(5318639, CardLocation.SpellZone, 1);
        Chain(duster, 0);
        Check(!Accept(bot.MonsterZone[0], 0), "I:P waits for a lasting target");
        duel.Fields[1].MonsterZone[0] = Card(Marcher, CardLocation.MonsterZone, 1);
        Chain(bot.MonsterZone[1], 0);
        Check(!Accept(bot.MonsterZone[0], 0), "I:P waits for Elf material");
        Check(!Accept(Card(Assist, CardLocation.SpellZone), 1), "Assist preserves pending materials");
        Check(!Accept(Card(Surprise, CardLocation.SpellZone), 0), "no double bounce on own chain");
        Finish();
        Check(Accept(bot.MonsterZone[0], 0), "I:P live after resolution");

        Start();
        bot.ExtraDeck.Clear();
        var spent = new[] { Snatchy, Snatchy, LollipoWay, CupsyWay, CookyWay }.Select(id => Card(id, CardLocation.Grave)).ToArray();
        foreach (var card in spent)
            bot.Graveyard.Add(card);
        var recycle = Card(Mignon, CardLocation.Grave);
        Check(Accept(recycle, 2), "recycle spent Extra Deck");
        Chain(recycle, 2);
        var pair = Select(HintMsg.ToDeck, 2, 2, spent);
        Check(pair.Any(c => c.Id == CupsyWay) && pair.Any(c => c.Id == Snatchy), "restore both halves of a Synchro");
        bot.MonsterZone[0] = Card(Snatchy, CardLocation.MonsterZone);
        pair = Select(HintMsg.ToDeck, 2, 2, spent);
        Check(pair.Any(c => c.Id == CupsyWay) && pair.Any(c => c.Id == LollipoWay), "two Ways with a live Link-1");

        Start(Marshmao, LittleKnight);
        duel.Turn = 3;
        bot.SpellZone[5] = mignon;
        main = Idle(true);
        main.SummonableCards.Add(spare);
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Summon, "add Mignon damage despite a Level 1");
        main.CanBattlePhase = false;
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.ToEndPhase, "hold spare without battle");
        main.CanBattlePhase = true;
        duel.Fields[1].LifePoints = 2000;
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.ToBattlePhase, "lethal first");
        Chain(surprise, 0);
        duel.SolvingChainIndex = 1;
        ai.OnMove(bot.MonsterZone[0], 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
        Finish();
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Summon, "revived Marshmao cannot attack directly");
        ai.OnNewTurn();
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.ToBattlePhase, "direct attack restriction retires");

        Start();
        main = Idle();
        bot.Hand.Add(Card(42141493, CardLocation.Hand));
        main.SpellSetableCards.Add(surprise);
        main.SpellSetableCards.Add(Card(10045474, CardLocation.Hand));
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.ToEndPhase, "keep Fuwalos and Impermanence live");
        bot.Hand.Clear();
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SetSpell, "set as usual without Fuwalos");
    }

    private static MainPhase StalledWay(bool disabled, bool offerElf)
    {
        Start();
        duel.Turn = 2;
        bot.MonsterZone[2] = Card(Herald, CardLocation.MonsterZone);
        bot.MonsterZone[2].Sequence = 2;
        bot.MonsterZone[3] = Card(LollipoWay, CardLocation.MonsterZone, 0, disabled);
        bot.MonsterZone[3].Sequence = 3;
        bot.SpellZone[5] = Card(93360904, CardLocation.SpellZone);
        bot.Hand.Add(Card(97268402, CardLocation.Hand));
        bot.Hand.Add(Card(Cupsy, CardLocation.Hand));
        var main = Idle(true);
        if (offerElf)
            main.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == Elf));
        bot.Hand[1].ActionIndex[1] = main.SpecialSummonableCards.Count;
        main.SpecialSummonableCards.Add(bot.Hand[1]);
        return main;
    }

    private static void ContinueWithCupsy()
    {
        var main = StalledWay(true, true);
        var choice = ai.OnSelectIdleCmd(main);
        Check(choice.Action == MainPhaseAction.MainAction.SpSummon && choice.Index == 1,
            "Offer Cupsy instead of passing with Marcher's negated Lollipo Way");
        bot.Hand.RemoveAt(1);
        bot.MonsterZone[0] = Card(Cupsy, CardLocation.MonsterZone);
        Check(Special(Elf) == Elf, "Elf after Cupsy");
        var pair = Select(HintMsg.LinkMaterial, 2, 2, bot.GetMonsters().ToArray());
        Check(pair.Any(c => c.Id == LollipoWay) && pair.Any(c => c.Id == Cupsy)
            && !pair.Any(c => c.Id == Herald), "Preserve Herald as Elf is made");
        Start(Herald, Elf);
        var way = Card(LollipoWay, CardLocation.Grave);
        bot.Graveyard.Add(way);
        Check(Accept(bot.MonsterZone[1], 0), "Elf can revive Way");
        Chain(bot.MonsterZone[1], 0);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.SpSummon, 1, 1, Card(CupsyWay, CardLocation.Grave), way)[0] == way,
            "Prefer Lollipo Way for Elf");
        Finish();
        main = StalledWay(false, true);
        Check(ai.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.SpSummon, "Leave live Way alone");
        main = StalledWay(true, false);
        Check(ai.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.SpSummon, "Require offered Elf");
        main = StalledWay(true, true);
        bot.Graveyard.Add(Card(Marshmao, CardLocation.Grave));
        bot.Hand.Add(Card(Surprise, CardLocation.Hand));
        Check(ai.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.SpSummon, "Preserve Marshmao recovery");
        main = StalledWay(true, true);
        duel.Fields[1].SpellZone[0] = Card(30241314, CardLocation.SpellZone, 1);
        Check(ai.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.SpSummon, "Macro Cosmos prevents revival");
        foreach (var draw in new[] { 23434538, 42141493, 84192580, 87126721 })
        {
            main = StalledWay(true, true);
            Chain(Card(draw, CardLocation.Hand, 1), 0);
            Finish();
            Check(ai.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.SpSummon, "Avoid feeding draw effect " + draw);
        }

        Start(CupsyWay);
        bot.Graveyard.Add(Card(Cupsy, CardLocation.Grave));
        Chain(bot.MonsterZone[0], 0);
        duel.SolvingChainIndex = 1;
        foreach (var id in new[] { Surprise, Cooky, Marshmao, 10045474, 14558127, 24224830, 27204311 })
            bot.Hand.Add(Card(id, CardLocation.Hand));
        Check(Select(HintMsg.Discard, 1, 1, bot.Hand.ToArray())[0].Id == Marshmao,
            "Keep live interruptions and recover Marshmao via Lollipo");
        bot.Hand.Add(Card(97268402, CardLocation.Hand));
        Check(Select(HintMsg.Discard, 1, 1, bot.Hand.ToArray())[0].Id != Marshmao, "Keep I:P line when spare discard available");
        bot.Hand.RemoveAt(bot.Hand.Count - 1);
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == LollipoWay));
        Check(Select(HintMsg.Discard, 1, 1, bot.Hand.ToArray())[0].Id != Marshmao, "No recovery without Lollipo Way");
    }

    public static int Main(string[] args)
    {
        try
        {
            NamedCardsManager.Init(args[0]);
            Search();
            Routes();
            Interruptions();
            Recovery();
            ArenaDecisions();
            ContinueWithCupsy();
            Console.WriteLine("Yummy synthetic decisions and prompt checks passed: " + checkedCount);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
