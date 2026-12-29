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
        ChainWithDescription(card, card.Id * 16 + offset);
    }

    private static void ChainWithDescription(ClientCard card, int description)
    {
        ai.OnChaining(card, card.Controller);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, description));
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
        return Special(false, offers);
    }

    private static int Special(bool battle, params int[] offers)
    {
        var main = Idle(battle);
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

    private static ClientCard SpentSynchro(int id)
    {
        var card = bot.ExtraDeck.First(c => c.Id == id);
        bot.ExtraDeck.Remove(card);
        card.Location = CardLocation.Grave;
        card.Sequence = bot.Graveyard.Count;
        bot.Graveyard.Add(card);
        return card;
    }

    private static void SorrowcatRecovery()
    {
        const int Crow = 24508238;
        foreach (string state in new[] { "Way", "Herald", "Crow", "Marcher", "no partner" })
        {
            Start(state == "no partner" ? new int[0] : new[] { Marshmao });
            duel.Turn = 3;
            ai.OnNewPhase();
            bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Gravity));
            bot.MonsterZone[5] = Card(Gravity, CardLocation.MonsterZone);
            bot.MonsterZone[5].Sequence = 5;
            var cat = SpentSynchro(Sorrowcat);
            var offers = new List<ClientCard>();
            if (state == "Way" || state == "Marcher")
                offers.Add(SpentSynchro(Marcher));
            if (state != "Marcher")
                offers.Add(SpentSynchro(CupsyWay));
            bool spentHerald = state != "Marcher" && state != "Way";
            if (spentHerald)
                offers.Add(SpentSynchro(Herald));
            if (state == "Crow")
                offers.Reverse();

            var main = Idle();
            main.ActivableCards.Add(cat);
            main.ActivableDescs.Add(Sorrowcat * 16 + 1);
            main.ActivableIndexes.Add(0);
            if (spentHerald && state != "no partner")
                main.SpecialSummonableCards.Add(bot.ExtraDeck.Single(c => c.Id == LollipoWay));
            var action = ai.OnSelectIdleCmd(main);
            if (state == "no partner")
            {
                Check(action.Action == MainPhaseAction.MainAction.ToEndPhase && !ai.HaveSelectedCards(),
                    "keep Sorrowcat in the grave without a non-Tuner");
                continue;
            }
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
                "revive Sorrowcat before spending Marshmao in " + state);
            Chain(cat, 1);
            // The script targets another Synchro at activation. Returning it
            // to the Extra Deck is part of resolution, not the cost.
            var target = Select(HintMsg.ToDeck, 1, 1, offers.ToArray()).Single();
            int expected = spentHerald ? Herald : state == "Marcher" ? Marcher : CupsyWay;
            Check(target.Id == expected, "Sorrowcat returns the needed Synchro in " + state);
            duel.CurrentChainInfo.Last().Targets.Add(target);
            if (state == "Crow")
            {
                Chain(Card(Crow, CardLocation.Grave, 1), 0);
                duel.CurrentChainInfo.Last().Targets.Add(target);
                duel.SolvingChainIndex = 2;
                bot.Graveyard.Remove(target);
                target.Location = CardLocation.Removed;
                bot.Banished.Add(target);
                ai.OnMove(target, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
                ai.OnChainSolved(2);
                Finish();
                Check(bot.Graveyard.Contains(cat) && !bot.HasInExtra(Herald) && !ai.HaveSelectedCards(),
                    "Crow removes Herald before Sorrowcat can return");
                Check(Special(LollipoWay) == LollipoWay, "recover through Gravity and Marshmao after Crow");
                continue;
            }
            duel.SolvingChainIndex = 1;
            bot.Graveyard.Remove(target);
            target.Location = CardLocation.Extra;
            bot.ExtraDeck.Add(target);
            ai.OnMove(target, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Extra);
            bot.Graveyard.Remove(cat);
            var revived = bot.MonsterZone[1] = Card(Sorrowcat, CardLocation.MonsterZone);
            revived.Sequence = 1;
            revived.IsSpecialSummoned = true;
            ai.OnMove(revived, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
            Finish();
            Check(Special(Herald) == Herald, "make Herald after Sorrowcat recycles " + state);
            var pair = Select(HintMsg.SynchroMaterial, 2, 2, revived, bot.MonsterZone[0]);
            Check(pair.Contains(revived) && pair.Contains(bot.MonsterZone[0]), "use Sorrowcat and Marshmao");
        }

        Start(Marshmao);
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Sorrowcat));
        bot.MonsterZone[5] = Card(Sorrowcat, CardLocation.MonsterZone);
        bot.MonsterZone[5].Sequence = 5;
        SpentSynchro(Herald);
        Check(Special(Gravity) == Gravity, "link away Sorrowcat to recover the spent Herald");
    }

    private static void SorrowcatEntry()
    {
        const int Necrovalley = 47355498;
        foreach (string state in new[] { "fresh Herald", "spent Herald", "no Surprise", "no planner", "occupied",
            "Necrovalley", "spent Gravity", "banished Herald" })
        {
            Start(CupsyWay, Marshmao, Cooky);
            duel.Turn = 3;
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == CupsyWay));
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Snatchy));
            bot.Graveyard.Add(Card(Snatchy, CardLocation.Grave));
            bot.SpellZone[5] = Card(Mignon, CardLocation.SpellZone);
            if (state != "no Surprise")
                DrawHand(Surprise);
            if (state == "banished Herald")
            {
                bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Herald));
                bot.Banished.Add(Card(Herald, CardLocation.Removed));
            }
            else if (state != "fresh Herald")
                SpentSynchro(Herald);
            if (state == "occupied")
            {
                bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Elf));
                bot.MonsterZone[5] = Card(Elf, CardLocation.MonsterZone);
                bot.MonsterZone[5].Sequence = 5;
            }
            if (state == "Necrovalley")
                duel.Fields[1].SpellZone[5] = Card(Necrovalley, CardLocation.SpellZone, 1);
            if (state == "spent Gravity")
            {
                bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Gravity));
                bot.Graveyard.Add(Card(Gravity, CardLocation.Grave));
            }
            if (state == "no planner")
                ((System.Threading.CancellationTokenSource)PlannerField("_lifetime")).Cancel();

            int choice = state == "no Surprise" ? Special(Sorrowcat, Marcher) : Special(Marcher, Sorrowcat);
            if (state == "fresh Herald")
                Check(choice == Marcher, "keep Marcher when Herald is still in the Extra Deck");
            else if (state == "spent Herald" || state == "no Surprise" || state == "no planner")
            {
                Check(choice == Sorrowcat, "enter the Gravity route with " + state);
                Check(Select(HintMsg.SynchroMaterial, 1, 1, bot.MonsterZone[1], bot.MonsterZone[2]).Single().Id == Cooky,
                    "reserve Marshmao for the recovered Herald");
                Check(ai.OnSelectPlace(Sorrowcat, 1, Zones.z3 | Zones.z5) == Zones.z5, "leave Sorrowcat in Gravity's zone");
            }
            else
                Check(choice != Sorrowcat, "do not enter a blocked Gravity route in " + state);
        }
    }

    private static void SorrowcatFreesExtraZone()
    {
        foreach (bool plan in new[] { true, false })
        {
            foreach (bool duplicate in new[] { false, true })
            {
                Start(CupsyWay, Marshmao, Cooky);
                duel.Turn = 3;
                SpentSynchro(Herald);
                int zone = plan ? 5 : 6;
                var way = bot.MonsterZone[zone] = bot.MonsterZone[0];
                way.Sequence = zone;
                bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == CupsyWay));
                bot.MonsterZone[0] = duplicate ? Card(CupsyWay, CardLocation.MonsterZone) : null;
                if (duplicate)
                    bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == CupsyWay));
                if (!plan)
                    ((System.Threading.CancellationTokenSource)PlannerField("_lifetime")).Cancel();

                Check(Special(Marcher, Sorrowcat) == Sorrowcat, "Cupsy Way can free its own Extra Monster Zone");
                Check(!plan || PlannerCounter("_alternatives") > 0, "the planner sees the vacated zone");
                if (duplicate)
                {
                    var tuners = plan ? new[] { bot.MonsterZone[0], way } : new[] { way, bot.MonsterZone[0] };
                    Check(Select(HintMsg.SynchroMaterial, 1, 1, tuners).Single() == way,
                        "use the Extra Monster Zone copy of Cupsy Way");
                }
                Check(Select(HintMsg.SynchroMaterial, 1, 1, bot.MonsterZone[1], bot.MonsterZone[2]).Single().Id == Cooky,
                    "keep Marshmao for Herald after freeing the zone");
                uint released = (uint)(plan ? Zones.z5 : Zones.z6);
                Check(ai.OnSelectPlace(Sorrowcat, 1, Zones.z3 | released) == released,
                    "Sorrowcat occupies the released zone for Gravity");
            }
        }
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

    private static void KagariReturnedByShiina()
    {
        const int Krosea = 16922142, Shiina = 12197223;
        var enemy = duel.Fields[1];
        enemy.MonsterZone[0] = Card(Krosea, CardLocation.MonsterZone, 1);
        var kagari = Card(Kagari, CardLocation.MonsterZone);
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Kagari));
        duel.AddCard(CardLocation.MonsterZone, kagari, 0, 5, (int)CardPosition.FaceUpAttack, Kagari);
        ai.OnMove(kagari, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        duel.LastSummonPlayer = 0;
        duel.SummoningCards.Add(kagari);
        ai.OnSpSummoning();
        kagari.IsSpecialSummoned = true;
        duel.LastSummonedCards.Add(kagari);
        ai.OnSpSummoned();
        duel.SummoningCards.Clear();
        Chain(kagari, 0);
        duel.CurrentChainInfo.Last().Targets.Add(bot.Graveyard.Single(c => c.Id == Drones));
        Chain(Card(Shiina, CardLocation.Hand, 1), 0);
        duel.SolvingChainIndex = 2;
        enemy.MonsterZone[0] = Card(Shiina, CardLocation.MonsterZone, 1);
        bot.MonsterZone[5] = null;
        duel.AddCard(CardLocation.Extra, kagari, 0, bot.ExtraDeck.Count, (int)CardPosition.FaceDownDefence, Kagari);
        ai.OnMove(kagari, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Extra);
        ai.OnChainSolved(2);
        // Drones is recovered and replayed. Its final location is the GY.
        Finish();
        duel.LastSummonedCards.Clear();
    }

    private static void DronesAfterKagari()
    {
        const int OneForOne = 2295440, Kristya = 59509952;
        foreach (bool plan in new[] { true, false })
        {
            foreach (string state in new[] { "02", "normal only", "spell only", "fresh", "reset",
                "no Snatchy", "lock", "no starter", "other body" })
            {
                Start();
                DrawHand(Drones, OneForOne, Marshmao, Drones, Cooky);
                var drones = bot.Hand.First(c => c.Id == Drones);
                bot.Hand.Remove(drones);
                duel.AddCard(CardLocation.Grave, drones, 0, 0, (int)CardPosition.FaceUpAttack, Drones);
                if (state != "fresh")
                    KagariReturnedByShiina();
                var token = bot.MonsterZone[0] = Card(Token, CardLocation.MonsterZone);
                token.Position = (int)CardPosition.FaceUpDefence;
                ai.OnMove(token, 0, 0, 0, (int)CardLocation.MonsterZone);
                if (state == "reset")
                {
                    duel.Turn += 2;
                    ai.OnNewTurn();
                    ai.OnNewPhase();
                }
                if (state == "no Snatchy")
                    foreach (var link in bot.ExtraDeck.Where(c => c.Id == Snatchy).ToList())
                        bot.ExtraDeck.Remove(link);
                if (state == "lock")
                    duel.Fields[1].MonsterZone[1] = Card(Kristya, CardLocation.MonsterZone, 1);
                if (state == "other body")
                    bot.MonsterZone[0] = Card(Cupsy, CardLocation.MonsterZone);
                if (!plan)
                    ((System.Threading.CancellationTokenSource)PlannerField("_lifetime")).Cancel();
                var main = Idle();
                if (state == "fresh" || state == "reset")
                    main.SpecialSummonableCards.Add(bot.ExtraDeck.Single(c => c.Id == Kagari));
                if (state != "spell only" && state != "no starter")
                    foreach (var card in bot.Hand.Where(c => c.IsCode(Marshmao, Cooky)))
                    {
                        card.ActionIndex[0] = main.SummonableCards.Count;
                        main.SummonableCards.Add(card);
                    }
                var spell = bot.Hand.Single(c => c.Id == OneForOne);
                if (state == "02" || state == "spell only")
                {
                    main.ActivableCards.Add(spell);
                    main.ActivableIndexes.Add(0);
                    main.ActivableDescs.Add(0);
                }
                var action = ai.OnSelectIdleCmd(main);
                if (state == "fresh" || state == "reset")
                {
                    Check(action.Action == MainPhaseAction.MainAction.SpSummon
                        && Select(HintMsg.LinkMaterial, 1, 1, token).Single() == token,
                        "Kagari is still available in " + state);
                    continue;
                }
                if (state != "02" && state != "normal only" && state != "spell only")
                {
                    Check(action.Action == MainPhaseAction.MainAction.ToEndPhase && !ai.HaveSelectedCards(),
                        "avoid a stranded Token line in " + state);
                    continue;
                }
                bool normal = action.Action == MainPhaseAction.MainAction.Summon;
                Check(normal ? state != "spell only" : state != "normal only" && action.Action == MainPhaseAction.MainAction.Activate,
                    "supply a Beast beside the second Drones Token after Kagari returns in " + state + " plan " + plan);
                int id;
                if (normal)
                {
                    var starter = main.SummonableCards[action.Index];
                    id = starter.Id;
                    bot.Hand.Remove(starter);
                }
                else
                {
                    bot.Hand.Remove(spell);
                    duel.AddCard(CardLocation.SpellZone, spell, 0, 0, (int)CardPosition.FaceUpAttack, OneForOne);
                    ChainWithDescription(spell, 0);
                    var paid = Select(HintMsg.ToGrave, 1, 1, bot.Hand.Where(c => c.IsMonster()).ToArray()).Single();
                    bot.Hand.Remove(paid);
                    duel.AddCard(CardLocation.Grave, paid, 0, 1, (int)CardPosition.FaceUpAttack, paid.Id);
                    duel.SolvingChainIndex = 1;
                    id = Select(HintMsg.SpSummon, 1, 1, Card(Cooky, CardLocation.Deck),
                        bot.Hand.Single(c => c.IsMonster()), Card(Cupsy, CardLocation.Deck)).Single().Id;
                    Check(id == Cupsy, "One for One chooses an offered Cupsy after paying a monster");
                    bot.SpellZone[0] = null;
                    duel.AddCard(CardLocation.Grave, spell, 0, 2, (int)CardPosition.FaceUpAttack, OneForOne);
                    Finish();
                }
                var beast = Card(id, CardLocation.MonsterZone);
                duel.AddCard(CardLocation.MonsterZone, beast, 0, 1, (int)CardPosition.FaceUpAttack, id);
                ai.OnMove(beast, 0, (int)(normal ? CardLocation.Hand : CardLocation.Deck), 0, (int)CardLocation.MonsterZone);
                if (normal)
                    ai.OnSummoning();
                Check(Special(Snatchy) == Snatchy && Select(HintMsg.LinkMaterial, 1, 1, beast).Single() == beast,
                    "only the LIGHT Beast is offered for Snatchy");
                ai.CleanSelectMaterials();
                bot.MonsterZone[1] = null;
                duel.AddCard(CardLocation.Grave, beast, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, id);
                var snatchy = Card(Snatchy, CardLocation.MonsterZone);
                bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Snatchy));
                duel.AddCard(CardLocation.MonsterZone, snatchy, 0, 5, (int)CardPosition.FaceUpAttack, Snatchy);
                Check(Special(CupsyWay) == CupsyWay, "follow Snatchy with Cupsy Way");
                Check(Select(HintMsg.SynchroMaterial, 2, 2, token, snatchy).Contains(token),
                    "use the remaining Token as the non-Tuner for Cupsy Way");
            }
        }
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

    private static void DynamicElfMaterials()
    {
        foreach (int level in new[] { 1, 2 })
        {
            foreach (bool tuner in new[] { false, true })
            {
                Start(CupsyWay, Cupsy, Marshmao);
                bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == CupsyWay));
                bot.SpellZone[5] = Card(Mignon, CardLocation.SpellZone);
                ClientCard marshmao = bot.MonsterZone[2];
                using (var stream = new MemoryStream())
                {
                    var writer = new BinaryWriter(stream);
                    writer.Write((int)(Query.Type | Query.Level));
                    writer.Write(marshmao.Data.Type | (tuner ? (int)CardType.Tuner : 0));
                    writer.Write(level);
                    stream.Position = 0;
                    marshmao.Update(new BinaryReader(stream), duel);
                }
                Check(marshmao.Level == level && marshmao.IsTuner() == tuner, "observed level and tuner flag");
                Check(Special(Elf) == Elf, "Elf remains legal when Marshmao cannot be a level one non-tuner");
                var materials = Select(HintMsg.LinkMaterial, 2, 2, bot.GetMonsters().ToArray());
                Check(materials.Contains(bot.MonsterZone[0]) && materials.Contains(marshmao),
                    "spend Cupsy Way and Marshmao to leave Cupsy");
            }
        }
    }

    private static void PostChainLink()
    {
        // I:P chooses S:P during resolution. Materials arrive as separate
        // one-card selection prompts after the chain has already ended.
        foreach (bool heraldFirst in new[] { false, true })
        {
            Start(Masquerena, Herald, LollipoWay, Elf);
            duel.Turn = 2;
            duel.Player = 1;
            duel.Fields[1].MonsterZone[0] = Card(69247929, CardLocation.MonsterZone, 1);
            ClientCard ip = bot.MonsterZone[0], herald = bot.MonsterZone[1];
            ClientCard way = bot.MonsterZone[2], elf = bot.MonsterZone[3];
            Check(Accept(ip, 0), "I:P answers a lasting target");
            Chain(ip, 0);
            duel.SolvingChainIndex = 1;
            var target = bot.ExtraDeck.First(c => c.Id == LittleKnight);
            Check(Select(HintMsg.SpSummon, 1, 1, target).Single() == target, "choose S:P on resolution");
            Finish();
            var offers = (heraldFirst ? new[] { herald, ip, way, elf } : new[] { ip, herald, way, elf }).ToList();
            var first = Select(HintMsg.LinkMaterial, 1, 1, offers.ToArray()).Single();
            var secondOffers = first == ip ? offers.Where(c => c != ip).ToArray() : new[] { ip };
            var second = Select(HintMsg.LinkMaterial, 1, 1, secondOffers).Single();
            Check((first == ip || second == ip) && first != herald && second != herald,
                "after I:P resolves, keep Herald even when offered first");
            Check(!ai.HaveSelectedCards(), "post-chain selections consumed");
        }
    }

    private static void SpentLinkMaterial()
    {
        Start(Masquerena, LollipoWay, Herald, Snatchy, Elf);
        duel.Turn = 2;
        duel.Player = 1;
        bot.MonsterZone[3] = Card(Snatchy, CardLocation.MonsterZone, 0, true);
        bot.MonsterZone[3].Sequence = 3;
        Chain(bot.MonsterZone[0], 0);
        duel.SolvingChainIndex = 1;
        Select(HintMsg.SpSummon, 1, 1, bot.ExtraDeck.First(c => c.Id == LittleKnight));
        Finish();
        var offers = bot.GetMonsters().ToList();
        var first = Select(HintMsg.LinkMaterial, 1, 1, offers.ToArray()).Single();
        offers.Remove(first);
        var second = Select(HintMsg.LinkMaterial, 1, 1, offers.ToArray()).Single();
        Check(first.Id == Masquerena && second.Id == Snatchy,
            "spend disabled Snatchy and keep live Herald and Way");
        ai.OnSpSummoning();
        Check(ai.Executor.OnSelectLinkMaterial(offers, 1, 1) == null, "I:P intent retires when summon begins");

        Start(Masquerena, LollipoWay, Herald, Elf);
        duel.Player = 1;
        Chain(bot.MonsterZone[0], 0);
        Finish(true);
        Check(ai.Executor.OnSelectLinkMaterial(bot.GetMonsters(), 1, 1) == null,
            "negated I:P does not take unrelated materials");
    }

    private static void DirectAttackLocks()
    {
        Start(LittleKnight, Cooky);
        var attacker = bot.BattlingMonster = bot.MonsterZone[1];
        duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true };
        Chain(bot.MonsterZone[0], 0);
        Finish();
        Check(!ai.Executor.OnSelectBattleDirectAttack(attacker, true), "S:P prevents another monster attacking directly");
        Check(!ai.OnSelectBattleReplay(), "do not replay as a direct attack under S:P");
        var action = ai.Executor.OnBattle(new[] { attacker }, new List<ClientCard>());
        Check(action != null && action.Action == BattlePhaseAction.BattleAction.ToMainPhaseTwo,
            "leave battle when no direct attack is allowed");
        ai.OnNewTurn();
        Check(ai.Executor.OnSelectBattleDirectAttack(attacker, true), "S:P lock expires");
        Chain(bot.MonsterZone[0], 0);
        Finish(true);
        Check(ai.Executor.OnSelectBattleDirectAttack(attacker, true), "negated S:P does not prevent direct attacks");
    }

    private static int PlannerCounter(string name)
    {
        var field = typeof(YummyExecutor).GetField(name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (field == null || field.FieldType != typeof(int))
            throw new InvalidOperationException("Missing planner diagnostic " + name);
        return (int)field.GetValue(ai.Executor);
    }

    private static void DrawHand(params int[] ids)
    {
        var remaining = File.ReadAllLines("Decks/AI_Yummy.ydk").SkipWhile(s => s != "#main")
            .Skip(1).TakeWhile(s => s != "#extra").Select(int.Parse).ToList();
        foreach (int id in ids)
        {
            if (!remaining.Remove(id))
                throw new InvalidOperationException("Cannot draw " + id);
            var card = Card(id, CardLocation.Hand);
            card.Sequence = bot.Hand.Count;
            bot.Hand.Add(card);
        }
        bot.SetInitialDeck(remaining.Select(id => NamedCard.Get(id)));
    }

    private static void RescueAshOnCupsy()
    {
        const int Ash = 14558127, MaxxC = 23434538, Called = 24224830, Veiler = 97268402, Imperm = 10045474;
        foreach (string state in new[] { "mirror", "reversed", "only Imperm", "only Veiler", "other Ash",
            "wrong target", "no Called", "disabled", "protected", "left field" })
        {
            Start();
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            DrawHand(Cupsy, state == "only Veiler" ? Cooky : Imperm, Ash, MaxxC, state == "only Imperm" ? Cooky : Veiler);
            var ash = bot.Hand[2];
            var maxx = bot.Hand[3];
            bot.Hand.Remove(maxx);
            duel.AddCard(CardLocation.Grave, maxx, 0, 0, (int)CardPosition.FaceUpAttack, MaxxC);
            var enemy = duel.Fields[1];
            var source = Card(Cupsy, CardLocation.MonsterZone, 1, state == "disabled");
            duel.AddCard(CardLocation.MonsterZone, source, 1, 0, (int)CardPosition.FaceUpAttack, Cupsy);
            var other = Card(Cupsy, CardLocation.MonsterZone, 1);
            if (state != "mirror")
                duel.AddCard(CardLocation.MonsterZone, other, 1, 1, (int)CardPosition.FaceUpAttack, Cupsy);
            if (state == "protected")
            {
                var elf = Card(Elf, CardLocation.MonsterZone, 1);
                duel.AddCard(CardLocation.MonsterZone, elf, 1, 5, (int)CardPosition.FaceUpAttack, Elf);
                Check(source.IsShouldNotBeTarget(), "Spright Elf protects Cupsy");
            }
            Chain(source, 1);
            var replies = bot.Hand.Where(c => c.Id == Imperm || c.Id == Veiler).ToArray();
            if (state == "reversed")
                Array.Reverse(replies);
            var opening = replies.Concat(new[] { ash }).ToArray();
            Check(ai.OnSelectChain(opening, opening.Select(c => c.Id == Veiler ? Veiler * 16 : 0).ToArray(),
                new bool[opening.Length]) == replies.Length, "Ash answers Cupsy first in " + state);
            ChainWithDescription(ash, 0);
            bot.Hand.Remove(ash);
            duel.AddCard(CardLocation.Grave, ash, 0, 1, (int)CardPosition.FaceUpAttack, Ash);
            ai.OnMove(ash, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
            if (state != "no Called")
            {
                ChainWithDescription(enemy.SpellZone[0] = Card(Called, CardLocation.SpellZone, 1), 0);
                var paid = state == "wrong target" ? maxx : ash;
                if (state == "other Ash")
                {
                    paid = Card(Ash, CardLocation.Grave);
                    bot.Graveyard.Add(paid);
                }
                duel.CurrentChainInfo.Last().Targets.Add(paid);
                duel.LastChainTargets.Add(paid);
                duel.ChainTargets.Add(paid);
            }
            if (state == "left field")
            {
                enemy.MonsterZone[0] = null;
                source.Location = CardLocation.Grave;
                enemy.Graveyard.Add(source);
            }
            int choice = ai.OnSelectChain(replies, replies.Select(c => c.Id == Veiler ? Veiler * 16 : 0).ToArray(),
                new bool[replies.Length]);
            if (state == "wrong target" || state == "no Called" || state == "disabled"
                || state == "protected" || state == "left field")
            {
                Check(choice < 0 && !ai.HaveSelectedCards(), "save the second interruption in " + state);
                continue;
            }

            int expected = state == "only Imperm" ? Imperm : Veiler;
            Check(choice >= 0 && replies[choice].Id == expected, "answer Called on Ash before Cupsy resolves in " + state);
            var reply = replies[choice];
            ChainWithDescription(reply, expected == Veiler ? Veiler * 16 : 0);
            bot.Hand.Remove(reply);
            var destination = expected == Veiler ? CardLocation.Grave : CardLocation.SpellZone;
            duel.AddCard(destination, reply, 0, 0, (int)CardPosition.FaceUpAttack, expected);
            ai.OnMove(reply, 0, (int)CardLocation.Hand, 0, (int)destination);
            var offered = state == "mirror" ? new[] { source } : new[] { other, source };
            Check(Select(HintMsg.Disable, 1, 1, offered).Single() == source && !ai.HaveSelectedCards(),
                "target the activating Cupsy, not a second copy");
            Finish(true);
            duel.LastChainTargets.Clear();
            duel.ChainTargets.Clear();
            if (state == "mirror" || state == "reversed")
            {
                enemy.MonsterZone[0] = null;
                var snatchy = enemy.MonsterZone[5] = Card(Snatchy, CardLocation.MonsterZone, 1);
                snatchy.Sequence = 5;
                Chain(snatchy, 0);
                offered = state == "mirror" ? new[] { snatchy } : new[] { other, snatchy };
                Check(ai.OnSelectChain(new[] { bot.Hand.Single(c => c.Id == Imperm) }, new[] { 0 }, new[] { false }) == 0
                    && Select(HintMsg.Disable, 1, 1, offered).Single() == snatchy,
                    "the next chain keeps Impermanence for Snatchy");
            }
        }
    }

    private static void SecondVeilerBeforeCalled()
    {
        const int Veiler = 97268402, Called = 24224830, Nibiru = 27204311;
        foreach (int id in new[] { Cupsy, Snatchy })
        {
            foreach (string state in new[] { "mirror", "reversed", "unanswered", "wrong Called target",
                "wrong Veiler target", "partner" })
            {
                if (state == "partner" && id != Snatchy)
                    continue;
                Start();
                duel.Player = 1;
                ai.OnNewTurn();
                ai.OnNewPhase();
                DrawHand(Cupsy, Veiler, Veiler, Nibiru, Called);
                var enemy = duel.Fields[1];
                var source = Card(id, CardLocation.MonsterZone, 1);
                duel.AddCard(CardLocation.MonsterZone, source, 1, id == Snatchy ? 5 : 0, (int)CardPosition.FaceUpAttack, id);
                if (id == Snatchy)
                    enemy.Graveyard.Add(Card(Cooky, CardLocation.Grave, 1));
                if (state == "partner" || state == "wrong Veiler target" || (state == "reversed" && id == Cupsy))
                    duel.AddCard(CardLocation.MonsterZone, Card(Cupsy, CardLocation.MonsterZone, 1),
                        1, 1, (int)CardPosition.FaceUpAttack, Cupsy);
                Chain(source, id == Cupsy ? 1 : 0);
                var offers = bot.Hand.Where(c => c.Id == Veiler).ToArray();
                if (state == "reversed")
                    Array.Reverse(offers);
                int desc = Veiler * 16;
                // In the mismatch control, supply an already-built link on another copy.
                int index = state == "wrong Veiler target" ? 0 : ai.OnSelectChain(offers, new[] { desc, desc }, new bool[2]);
                Check(index >= 0, "Veiler answers the first trigger of " + id);
                var paid = offers[index];
                var remaining = offers[1 - index];
                Chain(paid, 0);
                bot.Hand.Remove(paid);
                duel.AddCard(CardLocation.Grave, paid, 0, 0, (int)CardPosition.FaceUpAttack, Veiler);
                ai.OnMove(paid, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
                var targets = enemy.GetFaceupMonsters().OrderBy(c => c == source).ToArray();
                var selected = state == "wrong Veiler target" ? enemy.MonsterZone[1] : Select(HintMsg.Disable, 1, 1, targets).Single();
                Check((selected == source) == (state != "wrong Veiler target"), "first Veiler target in " + state);
                duel.CurrentChainInfo.Last().Targets.Add(selected);
                if (state != "unanswered")
                {
                    ChainWithDescription(enemy.SpellZone[0] = Card(Called, CardLocation.SpellZone, 1), 0);
                    var target = paid;
                    if (state == "wrong Called target")
                    {
                        target = Card(14558127, CardLocation.Grave);
                        bot.Graveyard.Add(target);
                    }
                    duel.CurrentChainInfo.Last().Targets.Add(target);
                    duel.LastChainTargets.Add(target);
                }
                bool cover = state == "mirror" || state == "reversed";
                Check(Accept(remaining, 0) == cover, "second Veiler before Called resolves on " + id + " in " + state);
                if (cover)
                {
                    Chain(remaining, 0);
                    bot.Hand.Remove(remaining);
                    duel.AddCard(CardLocation.Grave, remaining, 0, 1, (int)CardPosition.FaceUpAttack, Veiler);
                    ai.OnMove(remaining, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
                    Check(Select(HintMsg.Disable, 1, 1, targets).Single() == source && bot.Graveyard.Contains(paid),
                        "the other copy targets the original monster while the first cost is still paid");
                }
                Check(!ai.HaveSelectedCards(), "no leftover Veiler target in " + state);
            }
        }
    }

    private static void NibiruAfterDisable()
    {
        const int Veiler = 97268402, Imperm = 10045474, Called = 24224830, Nibiru = 27204311, Aluber = 62962630;
        foreach (int negate in new[] { Veiler, Imperm })
        {
            foreach (string state in new[] { "mirror", "Aluber", "other copy", "no trigger", "gone",
                "disabled", "negated search", "negated answer", "Called" })
            {
                if (state == "Called" && negate != Veiler)
                    continue;
                Start();
                duel.Player = 1;
                ai.OnNewTurn();
                ai.OnNewPhase();
                // In timing 17, Cupsy is summon five after Cooky, Snatchy,
                // Mignon reviving Cooky and the Synchro Summon of Cupsy Way.
                DrawHand(Cupsy, Imperm, negate, Called, Nibiru);
                var spent = bot.Hand.First(c => c.Id == Imperm);
                bot.Hand.Remove(spent);
                duel.AddCard(CardLocation.Grave, spent, 0, 0, (int)CardPosition.FaceUpAttack, Imperm);
                var enemy = duel.Fields[1];
                enemy.SpellZone[5] = Card(Mignon, CardLocation.SpellZone, 1);
                enemy.Graveyard.Add(RevivableExtraMonster(Snatchy));
                enemy.Graveyard.Add(Card(Cooky, CardLocation.Grave, 1));
                enemy.Graveyard.Add(Card(Veiler, CardLocation.Grave, 1));
                int id = state == "Aluber" ? Aluber : Cupsy;
                var source = Card(id, CardLocation.MonsterZone, 1);
                duel.AddCard(CardLocation.MonsterZone, source, 1, 0, (int)CardPosition.FaceUpAttack, id);
                var way = Card(CupsyWay, CardLocation.MonsterZone, 1);
                duel.AddCard(CardLocation.MonsterZone, way, 1, 1, (int)CardPosition.FaceUpAttack, CupsyWay);
                if (state != "no trigger")
                    Chain(source, id == Cupsy ? 1 : 0);
                var answer = bot.Hand.Single(c => c.Id == negate);
                var nibiru = bot.Hand.Single(c => c.Id == Nibiru);
                int desc = negate == Veiler ? Veiler * 16 : 0;
                bool replay = state == "mirror" || state == "Aluber";
                if (replay)
                    Check(ai.OnSelectChain(new[] { nibiru, answer }, new[] { Nibiru * 16, desc }, new bool[2]) == 1,
                        "disable the search before tributing its source with Nibiru");
                ChainWithDescription(answer, desc);
                bot.Hand.Remove(answer);
                var destination = negate == Veiler ? CardLocation.Grave : CardLocation.SpellZone;
                duel.AddCard(destination, answer, 0, negate == Veiler ? 1 : 0, (int)CardPosition.FaceUpAttack, negate);
                ai.OnMove(answer, 0, (int)CardLocation.Hand, 0, (int)destination);
                var target = replay ? Select(HintMsg.Disable, 1, 1, way, source).Single() : source;
                Check(target == source, "negate the exact search source " + id);
                if (state == "other copy")
                    target = enemy.MonsterZone[2] = Card(id, CardLocation.MonsterZone, 1);
                duel.CurrentChainInfo.Last().Targets.Add(target);
                duel.LastChainTargets.Add(target);
                duel.ChainTargets.Add(target);
                if (state == "gone")
                {
                    enemy.MonsterZone[0] = Card(id, CardLocation.MonsterZone, 1);
                    duel.AddCard(CardLocation.Grave, source, 1, 3, (int)CardPosition.FaceUpAttack, id);
                }
                if (state == "disabled")
                    DisableMonster(source);
                if (state == "negated search" || state == "negated answer")
                    duel.NegatedChainIndexList.Add(state == "negated search" ? 1 : 2);
                if (state == "Called")
                {
                    ChainWithDescription(enemy.SpellZone[0] = Card(Called, CardLocation.SpellZone, 1), 0);
                    duel.CurrentChainInfo.Last().Targets.Add(answer);
                    duel.LastChainTargets.Clear();
                    duel.LastChainTargets.Add(answer);
                }
                Check(Accept(nibiru, 0) == !replay && !ai.HaveSelectedCards(),
                    "Nibiru timing behind " + negate + " in " + state);
                if (!replay)
                    continue;
                DisableMonster(source);
                duel.SolvingChainIndex = 2;
                ai.OnChainSolved(2);
                Finish(true);
                duel.ChainTargets.Clear();
                duel.LastChainTargets.Clear();
                Check(Accept(nibiru, 0), "take the next Nibiru offer after the search was stopped by " + negate);
            }
        }
    }

    private static void DisableMonster(ClientCard card)
    {
        using (var stream = new MemoryStream())
        {
            var writer = new BinaryWriter(stream);
            writer.Write((int)Query.Status);
            writer.Write(1);
            stream.Position = 0;
            card.Update(new BinaryReader(stream), duel);
        }
    }

    private static void SurpriseBeforeHerald()
    {
        const int Typhoon = 5318639, Chant = 67115133, Bandit = 24203749, Imperm = 10045474;
        const int Necrovalley = 47355498, Kristya = 59509952;
        int revive = Surprise * 16 + 2, field = Surprise * 16 + 3;
        foreach (string state in new[] { "02", "reversed", "Chant", "other copy", "gone", "omitted", "other target",
            "dead column", "adjacent", "negated MST", "spent", "pending", "reset", "lock", "full", "Necrovalley",
            "hand", "sent Way", "sent Link", "proper Link", "Way omitted" })
        {
            Start();
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            DrawHand(Drones, Surprise, Mignon);
            var enemy = duel.Fields[1];
            enemy.MonsterZone[0] = Card(Bandit, CardLocation.MonsterZone, 1);
            var herald = Card(Herald, CardLocation.MonsterZone);
            bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Herald));
            duel.AddCard(CardLocation.MonsterZone, herald, 0, 2, (int)CardPosition.FaceUpAttack, Herald);
            var surprise = bot.Hand.Single(c => c.Id == Surprise);
            var mignon = bot.Hand.Single(c => c.Id == Mignon);
            bot.Hand.Remove(surprise);
            bot.Hand.Remove(mignon);
            duel.AddCard(CardLocation.SpellZone, surprise, 0, 2, (int)CardPosition.FaceDownDefence, Surprise);
            duel.AddCard(CardLocation.SpellZone, mignon, 0, 5, (int)CardPosition.FaceUpAttack, Mignon);
            // Bandit tributed S:P and Lollipo Way. A Way merely sent from
            // the Extra Deck would not have the same revival permission.
            int id = state == "sent Link" || state == "proper Link" ? Snatchy : LollipoWay;
            var monster = state == "sent Link" || state == "sent Way" ? Card(id, CardLocation.Grave)
                : RevivableExtraMonster(id);
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == id));
            duel.AddCard(CardLocation.Grave, monster, 0, 0, (int)CardPosition.FaceUpAttack, id);
            SpentSynchro(LittleKnight);
            var cooky = Card(Cooky, CardLocation.Grave);
            if (state == "02" || state == "reversed" || state == "Chant" || state == "Way omitted")
                bot.Graveyard.Add(cooky);
            if (state == "lock")
                enemy.MonsterZone[1] = Card(Kristya, CardLocation.MonsterZone, 1);
            if (state == "full")
                for (int i = 0; i < 5; i++)
                    if (bot.MonsterZone[i] == null)
                        bot.MonsterZone[i] = Card(Token, CardLocation.MonsterZone);
            if (state == "Necrovalley" || state == "hand")
                enemy.SpellZone[5] = Card(Necrovalley, CardLocation.SpellZone, 1);
            if (state == "hand")
                bot.Hand.Add(Card(Cupsy, CardLocation.Hand));
            if (state == "dead column" || state == "adjacent")
            {
                ChainWithDescription(Card(Imperm, CardLocation.SpellZone, 1), 0);
                duel.SolvingChainIndex = 1;
                ai.OnHintZone(1, state == "dead column" ? 0x400 : 0x200);
                Finish();
            }
            if (state == "spent" || state == "reset" || state == "pending")
            {
                Chain(Card(Surprise, CardLocation.SpellZone), 0);
                Check(ai.OnSelectOption(new[] { field, revive }) == 1, "an earlier Surprise chose revival");
                if (state != "pending")
                    Finish(true);
                if (state == "reset")
                {
                    duel.Turn += 2;
                    ai.OnNewTurn();
                    ai.OnNewPhase();
                }
            }
            ChainWithDescription(enemy.SpellZone[0] = Card(Typhoon, CardLocation.SpellZone, 1), 0);
            var target = state == "other target" ? mignon : surprise;
            duel.CurrentChainInfo.Last().Targets.Add(target);
            duel.LastChainTargets.Add(target);
            duel.ChainTargets.Add(target);
            if (state == "negated MST")
                duel.NegatedChainIndexList.Add(1);
            var offers = new List<ClientCard> { herald };
            if (state == "other copy" || state == "gone")
            {
                var other = new ClientCard(Surprise, CardLocation.SpellZone, 1, (int)CardPosition.FaceDownDefence);
                offers.Add(bot.SpellZone[1] = other);
                if (state == "gone")
                {
                    bot.SpellZone[2] = null;
                    duel.AddCard(CardLocation.Grave, surprise, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, Surprise);
                }
            }
            if (state != "omitted" && state != "gone")
                offers.Add(surprise);
            if (state == "reversed")
                offers.Reverse();
            int index = ai.OnSelectChain(offers, offers.Select(c => c.Id * 16).ToArray(), new bool[offers.Count]);
            bool save = state == "02" || state == "reversed" || state == "Chant" || state == "other copy"
                || state == "adjacent" || state == "reset" || state == "hand" || state == "proper Link" || state == "Way omitted";
            Check(index >= 0 && offers[index] == (save ? surprise : herald) && !ai.HaveSelectedCards(),
                "preserve Herald only with an offered live Surprise revival in " + state);
            if (!save)
                continue;
            surprise.Position = (int)CardPosition.FaceUpAttack;
            Chain(surprise, 0);
            int[] options = state == "reversed" ? new[] { revive, field } : new[] { field, revive };
            Check(options[ai.OnSelectOption(options)] == revive, "choose revival over returning Mignon in " + state);
            if (state == "Chant")
            {
                Chain(enemy.SpellZone[1] = Card(Chant, CardLocation.SpellZone, 1), 0);
                Check(Accept(herald, 0) && !ai.HaveSelectedCards(), "Herald can stop Chant before Surprise resolves");
                continue;
            }
            duel.SolvingChainIndex = 2;
            var legal = state == "hand" ? new[] { bot.Hand.Single(c => c.Id == Cupsy) }
                : state == "Way omitted" ? new[] { cooky } : bot.Graveyard.Contains(cooky) ? new[] { cooky, monster } : new[] { monster };
            var revived = Select(HintMsg.SpSummon, 1, 1, legal).Single();
            Check(revived == (state == "Way omitted" || state == "hand" ? legal[0] : monster),
                "revive only from the actual offer in " + state);
            ai.OnChainSolved(2);
            Finish();
            duel.LastChainTargets.Clear();
            duel.ChainTargets.Clear();
            Chain(enemy.SpellZone[1] = Card(Chant, CardLocation.SpellZone, 1), 0);
            Check(Accept(herald, 0) && !ai.HaveSelectedCards(), "Herald still answers the next search in " + state);
        }
    }

    private static ClientCard RevivableExtraMonster(int id)
    {
        var card = Card(id, CardLocation.Grave, 1);
        using (var stream = new MemoryStream())
        {
            var writer = new BinaryWriter(stream);
            writer.Write((int)Query.Status);
            writer.Write(0x0008); // STATUS_PROC_COMPLETE
            stream.Position = 0;
            card.Update(new BinaryReader(stream), duel);
        }
        return card;
    }

    private static void RecordEnemyWayReturn(int id, bool negated)
    {
        ChainWithDescription(Card(Drones, CardLocation.SpellZone), 0);
        var enemy = duel.Fields[1];
        var prior = enemy.MonsterZone[0] = Card(id, CardLocation.MonsterZone, 1);
        Chain(prior, 1);
        enemy.MonsterZone[0] = null;
        duel.AddCard(CardLocation.Extra, prior, 1, 0, (int)CardPosition.FaceDownDefence, 0);
        ai.OnMove(prior, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Extra);
        duel.SolvingChainIndex = 2;
        if (negated)
            duel.NegatedChainIndexList.Add(2);
        ai.OnChainSolved(2);
        Finish();
    }

    private static void CupsyWayReturnWindow()
    {
        const int Veiler = 97268402, Imperm = 10045474, Ash = 14558127, Called = 24224830, Nibiru = 27204311;
        const int Kristya = 59509952, Necrovalley = 47355498;
        foreach (int reply in new[] { Veiler, Imperm })
        {
            foreach (string state in new[] { "15", "17", "27", "one", "proper Link", "sent Link", "own grave",
                "spell", "full Main", "full Extra", "Kristya", "disabled Kristya", "Necrovalley", "spent",
                "negated", "reset", "other Way", "Ash", "Cupsy" })
            {
                bool mirror = state == "15" || state == "17" || state == "27";
                if (mirror && reply == Imperm)
                    continue;
                Start();
                duel.Player = 1;
                ai.OnNewTurn();
                ai.OnNewPhase();
                var enemy = duel.Fields[1];
                if (mirror)
                {
                    DrawHand(Cupsy, Imperm, state == "17" ? Nibiru : Imperm, Veiler, state == "27" ? Marshmao : Called);
                    foreach (var used in bot.Hand.Where(c => c.Id == Imperm).ToList())
                    {
                        bot.Hand.Remove(used);
                        duel.AddCard(CardLocation.Grave, used, 0, 0, (int)CardPosition.FaceUpAttack, Imperm);
                    }
                    enemy.SpellZone[5] = Card(Mignon, CardLocation.SpellZone, 1);
                }
                else
                    DrawHand(reply, state == "Ash" ? Ash : Cupsy);
                if (state == "proper Link" || state == "sent Link" || mirror)
                {
                    var link = state == "sent Link" ? Card(Snatchy, CardLocation.Grave, 1) : RevivableExtraMonster(Snatchy);
                    enemy.Graveyard.Add(link);
                    Check(link.IsCanRevive() == (state != "sent Link"), "Snatchy revival status in " + state);
                }
                if (state == "own grave")
                    bot.Graveyard.Add(Card(Cupsy, CardLocation.Grave));
                else if (state == "spell")
                    enemy.Graveyard.Add(Card(Mignon, CardLocation.Grave, 1));
                else if (state != "proper Link" && state != "sent Link")
                    enemy.Graveyard.Add(Card(state == "17" ? Cooky : Cupsy, CardLocation.Grave, 1));
                if (state == "Kristya" || state == "disabled Kristya")
                    enemy.MonsterZone[1] = Card(Kristya, CardLocation.MonsterZone, 1, state == "disabled Kristya");
                if (state == "Necrovalley")
                    enemy.SpellZone[5] = Card(Necrovalley, CardLocation.SpellZone, 1);
                if (state == "spent" || state == "negated" || state == "reset" || state == "other Way")
                {
                    RecordEnemyWayReturn(state == "other Way" ? LollipoWay : CupsyWay, state == "negated");
                    if (state == "reset")
                    {
                        duel.Turn++;
                        duel.Player = 0;
                        ai.OnNewTurn();
                        duel.Turn++;
                        duel.Player = 1;
                        ai.OnNewTurn();
                        ai.OnNewPhase();
                    }
                }
                int id = state == "Cupsy" ? Cupsy : CupsyWay;
                var source = Card(id, CardLocation.MonsterZone, 1);
                duel.AddCard(CardLocation.MonsterZone, source, 1, state == "full Extra" ? 5 : 0,
                    (int)CardPosition.FaceUpAttack, id);
                if (state == "full Main" || state == "full Extra")
                    for (int i = 0; i < 5; i++)
                        if (enemy.MonsterZone[i] == null)
                            enemy.MonsterZone[i] = Card(Token, CardLocation.MonsterZone, 1);
                Chain(source, id == Cupsy ? 1 : 0);
                var offers = bot.Hand.Where(c => c.Id == reply || c.Id == Ash).ToArray();
                var descs = offers.Select(c => c.Id == Veiler ? Veiler * 16 : 0).ToArray();
                int choice = ai.OnSelectChain(offers, descs, new bool[offers.Length]);
                if (state == "Ash")
                {
                    Check(choice >= 0 && offers[choice].Id == Ash && !ai.HaveSelectedCards(),
                        "Ash can still negate the Cupsy Way search");
                    continue;
                }
                // Returning a Main Zone Way frees its slot. Necrovalley filters
                // the revival on resolution, after the return cost has been paid.
                bool dodge = mirror || state == "one" || state == "proper Link" || state == "full Main"
                    || state == "disabled Kristya" || state == "Necrovalley" || state == "reset" || state == "other Way";
                if (dodge)
                {
                    Check(choice < 0 && !ai.HaveSelectedCards(), "save " + reply + " against Cupsy Way in " + state);
                    continue;
                }
                Check(choice == 0, "use " + reply + " when the targeted negate still applies in " + state);
                var targets = enemy.GetFaceupMonsters().Where(c => c.HasType(CardType.Effect) && !c.IsDisabled())
                    .OrderBy(c => c == source).ToArray();
                Check(Select(HintMsg.Disable, 1, 1, targets).Single() == source && !ai.HaveSelectedCards(),
                    "disable the activating monster in " + state);
            }
        }
    }

    private static void OtherWayReturnWindows()
    {
        const int Veiler = 97268402, Imperm = 10045474, Called = 24224830;
        foreach (int way in new[] { LollipoWay, CookyWay })
        {
            foreach (string state in new[] { "15", "27", "49", "Veiler", "Imperm", "Cupsy returned",
                "other Way", "already returned", "two returns", "next turn", "no monster" })
            {
                bool mirror = state == "15" || state == "27" || state == "49";
                // Lollipo's Synchro trigger needs two revivable monsters, unlike Cooky's flip.
                if ((mirror && way != LollipoWay) || (state == "no monster" && way != CookyWay))
                    continue;
                Start();
                duel.Player = 1;
                ai.OnNewTurn();
                ai.OnNewPhase();
                int reply = state == "49" || state == "Imperm" || state == "two returns" ? Imperm : Veiler;
                var enemy = duel.Fields[1];
                if (mirror)
                {
                    DrawHand(Cupsy, Imperm, Imperm, reply, state == "27" ? Marshmao : Called);
                    foreach (var used in bot.Hand.Take(3).Skip(1).ToList())
                    {
                        bot.Hand.Remove(used);
                        duel.AddCard(CardLocation.Grave, used, 0, 0, (int)CardPosition.FaceUpAttack, Imperm);
                    }
                    enemy.SpellZone[5] = Card(Mignon, CardLocation.SpellZone, 1);
                    enemy.Graveyard.Add(RevivableExtraMonster(Snatchy));
                    enemy.Graveyard.Add(Card(Veiler, CardLocation.Grave, 1));
                    enemy.Graveyard.Add(RevivableExtraMonster(CupsyWay));
                    enemy.Graveyard.Add(RevivableExtraMonster(Snatchy));
                }
                else
                    DrawHand(reply);
                if (state != "no monster")
                {
                    enemy.Graveyard.Add(Card(Cupsy, CardLocation.Grave, 1));
                    enemy.Graveyard.Add(Card(Cooky, CardLocation.Grave, 1));
                }
                if (state == "already returned" || state == "two returns" || state == "next turn")
                    RecordEnemyWayReturn(way, true);
                if (state == "other Way" || state == "two returns")
                    RecordEnemyWayReturn(way == CookyWay ? LollipoWay : CookyWay, true);
                if (state == "Cupsy returned")
                    RecordEnemyWayReturn(CupsyWay, true);
                if (state == "next turn")
                {
                    duel.Turn = 2;
                    duel.Player = 0;
                    ai.OnNewTurn();
                    duel.Turn = 3;
                    duel.Player = 1;
                    ai.OnNewTurn();
                    ai.OnNewPhase();
                }
                var source = enemy.MonsterZone[0] = Card(way, CardLocation.MonsterZone, 1);
                Chain(source, 0);
                if (way == CookyWay)
                {
                    var target = enemy.MonsterZone[1] = Card(Marshmao, CardLocation.MonsterZone, 1);
                    target.Sequence = 1;
                    duel.CurrentChainInfo.Last().Targets.Add(target);
                }
                var card = bot.Hand.Single(c => c.Id == reply);
                int choice = ai.OnSelectChain(new[] { card }, new[] { reply == Veiler ? Veiler * 16 : 0 }, new bool[1]);
                string label = way + " in " + state;
                if (state == "already returned" || state == "two returns" || state == "no monster")
                {
                    Check(choice == 0, "use the saved negate against " + label);
                    Check(Select(HintMsg.Disable, 1, 1, enemy.GetFaceupMonsters().OrderBy(c => c == source).ToArray())
                        .Single() == source, "disable the triggering Way " + label);
                }
                else
                    Check(choice < 0, "preserve " + reply + " against the return of " + label);
                Check(!ai.HaveSelectedCards(), "no leftover target after " + label);
            }
        }
    }

    private static void CalledAfterHandCost()
    {
        const int Called = 24224830, Ash = 14558127, AltAsh = 14558128, MaxxC = 23434538;
        foreach (string state in new[] { "banished", "ordinary", "other Ash", "alternate art", "Maxx C" })
        {
            Start(Cupsy);
            duel.Turn = 2;
            ai.OnNewPhase();
            DrawHand(Called, 10045474);
            var called = bot.Hand[0];
            var enemy = duel.Fields[1];
            var marcher = Card(Marcher, CardLocation.Grave, 1);
            enemy.Graveyard.Add(marcher);
            bool redirect = state != "ordinary" && state != "Maxx C";
            if (redirect)
                enemy.MonsterZone[0] = Card(Herald, CardLocation.MonsterZone, 1);
            Chain(bot.MonsterZone[0], 1);
            int id = state == "Maxx C" ? MaxxC : Ash;
            var answer = Card(id, CardLocation.Hand, 1);
            ChainWithDescription(answer, id == Ash ? 0 : MaxxC * 16);
            var destination = redirect ? CardLocation.Removed : CardLocation.Grave;
            duel.AddCard(destination, answer, 1, 0, (int)CardPosition.FaceUpAttack, id);
            ai.OnMove(answer, 1, (int)CardLocation.Hand, 1, (int)destination);
            var target = answer;
            if (state == "other Ash" || state == "alternate art")
            {
                target = Card(state == "alternate art" ? AltAsh : Ash, CardLocation.Grave, 1);
                enemy.Graveyard.Add(target);
            }
            // Marcher makes Called legal even if Herald redirected the only Ash.
            int pick = ai.OnSelectChain(new[] { called }, new[] { 0 }, new[] { false });
            if (state == "banished")
            {
                Check(pick < 0 && !ai.HaveSelectedCards(), "save Called when Ash was banished and only Marcher remains");
                continue;
            }
            Check(pick == 0, "use Called with a matching graveyard name after " + state);
            bot.Hand.Remove(called);
            duel.AddCard(CardLocation.SpellZone, called, 0, 0, (int)CardPosition.FaceUpAttack, Called);
            ChainWithDescription(called, 0);
            var offers = state == "alternate art" ? new[] { target, marcher } : new[] { marcher, target };
            Check(Select(HintMsg.Remove, 1, 1, offers).Single() == target && !ai.HaveSelectedCards(),
                "Called targets the offered matching name after " + state);
        }
    }

    private static ClientCard EnemyGrave(int id)
    {
        var card = Card(id, CardLocation.Grave, 1);
        duel.AddCard(CardLocation.Grave, card, 1, 0, (int)CardPosition.FaceUpAttack, id);
        return card;
    }

    private static void AssistBeforeMignon()
    {
        const int FossilDyna = 42009836;
        foreach (string state in new[] { "51", "reversed", "spent", "negated", "reset", "pending", "no field",
            "disabled Mignon", "disabled Link", "second Link", "lock", "no starter", "revivable Way",
            "sent Way", "Link 2", "Link 2 live", "not offered", "left field" })
        {
            Start();
            duel.Turn = 3;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            DrawHand(Marshmao);
            bot.LifePoints = 8100;
            var enemy = duel.Fields[1];
            enemy.LifePoints = 7900;
            var assist = bot.SpellZone[2] = Card(Assist, CardLocation.SpellZone);
            var cost = bot.SpellZone[5] = Card(Mignon, CardLocation.SpellZone);
            var field = Card(Mignon, CardLocation.SpellZone, 1);
            if (state != "no field")
                enemy.SpellZone[5] = field;
            if (state == "disabled Mignon")
                DisableMonster(field);
            var elf = Card(Elf, CardLocation.MonsterZone, 1);
            var link = Card(Snatchy, CardLocation.MonsterZone, 1, state == "disabled Link");
            duel.AddCard(CardLocation.MonsterZone, elf, 1, 5, (int)CardPosition.FaceUpAttack, Elf);
            duel.AddCard(CardLocation.MonsterZone, link, 1, 0, (int)CardPosition.FaceUpAttack, Snatchy);
            Check(link.IsShouldNotBeTarget(), "Assist returns even a Link protected by Elf");
            if (state == "second Link" || state == "lock")
            {
                int id = state == "second Link" ? Kagari : FossilDyna;
                duel.AddCard(CardLocation.MonsterZone, Card(id, CardLocation.MonsterZone, 1), 1, 1,
                    (int)CardPosition.FaceUpAttack, id);
            }
            if (state != "no starter")
            {
                EnemyGrave(Cupsy);
                EnemyGrave(Cooky);
                EnemyGrave(Marshmao);
            }
            enemy.Graveyard.Add(RevivableExtraMonster(Snatchy));
            enemy.Graveyard.Add(RevivableExtraMonster(Snatchy));
            enemy.Graveyard.Add(RevivableExtraMonster(Marcher));
            if (state == "revivable Way" || state == "sent Way")
                enemy.Graveyard.Add(state == "sent Way" ? Card(CupsyWay, CardLocation.Grave, 1) : RevivableExtraMonster(CupsyWay));
            if (state == "Link 2" || state == "Link 2 live")
                enemy.Graveyard.Add(RevivableExtraMonster(Masquerena));
            if (state == "Link 2 live")
                bot.MonsterZone[0] = Card(Token, CardLocation.MonsterZone);
            if (state == "spent" || state == "negated" || state == "reset" || state == "pending")
            {
                Chain(field, 1);
                duel.CurrentChainInfo.Last().Targets.Add(enemy.Graveyard.First(c => c.Id == Cupsy));
                if (state != "pending")
                    Finish(state == "negated");
                if (state == "reset")
                {
                    duel.Turn += 2;
                    ai.OnNewTurn();
                    ai.OnNewPhase();
                }
            }
            Check(Accept(assist, 1), "Assist responds to the Link board in " + state);
            Chain(assist, 1);
            Check(Select(HintMsg.ToGrave, 1, 1, cost).Single() == cost, "pay with our active Mignon");
            bot.SpellZone[2] = bot.SpellZone[5] = null;
            foreach (var paid in new[] { assist, cost })
            {
                duel.AddCard(CardLocation.Grave, paid, 0, bot.Graveyard.Count, (int)CardPosition.FaceUpAttack, paid.Id);
                ai.OnMove(paid, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
            }
            var own = Card(Snatchy, CardLocation.Grave);
            bot.Graveyard.Add(own);
            duel.SolvingChainIndex = duel.CurrentChainInfo.Count;
            if (state == "left field")
            {
                enemy.MonsterZone[0] = null;
                duel.AddCard(CardLocation.Grave, link, 1, enemy.Graveyard.Count, (int)CardPosition.FaceUpAttack, Snatchy);
            }
            // Mignon counts this single LIGHT Beast at resolution. Elf is the
            // higher-ATK fallback but cannot revive either Link-1 or Marcher.
            if (state != "left field")
                ObservedStats(link, state == "no field" || state == "disabled Mignon" ? 600 : 1100, 0);
            var offers = bot.Graveyard.Concat(enemy.Graveyard).Concat(enemy.GetFaceupMonsters())
                .Concat(enemy.SpellZone.Where(c => c != null)).Where(c => state != "not offered" || c != link).ToList();
            if (state == "reversed")
                offers.Reverse();
            bool interrupt = state == "51" || state == "reversed" || state == "reset" || state == "disabled Link"
                || state == "sent Way" || state == "Link 2";
            var expected = interrupt ? link : state == "second Link" ? enemy.MonsterZone[1] : elf;
            Check(Select(HintMsg.ReturnToHand, 1, 1, offers.ToArray()).Single() == expected && !ai.HaveSelectedCards(),
                "Assist returns the live Link only before an available Mignon revival in " + state);
        }
    }

    private static void SaveAshForBrandedFusion()
    {
        const int Aluber = 62962630, Kitt = 45484331, Quem = 45883110, BrandedFusion = 44362883;
        const int Ash = 14558127, AltAsh = 14558128, Veiler = 97268402, Imperm = 10045474;
        const int OneForOne = 2295440, RoyalDecree = 51452091;
        foreach (int id in new[] { Aluber, Kitt, Quem })
        {
            foreach (string state in new[] { "opening", "reverse", "Imperm", "both", "other copy", "no Ash",
                "Ash alone", "alternate art", "protected", "disabled", "Decree" })
            {
                if (id == Quem && state != "opening" && state != "Imperm")
                    continue;
                Start();
                duel.Player = 1;
                if (state == "Decree")
                    duel.Turn = 3;
                ai.OnNewTurn();
                ai.OnNewPhase();
                DrawHand(Mignon, state == "no Ash" ? Cupsy : Ash,
                    state == "both" || state == "no Ash" ? Imperm : Ash,
                    state == "Imperm" || state == "Decree" ? Imperm : Veiler, OneForOne);
                if (state == "alternate art")
                    foreach (var ash in bot.Hand.Where(c => c.Id == Ash))
                        ash.SetId(AltAsh);
                var enemy = duel.Fields[1];
                var source = Card(id, CardLocation.MonsterZone, 1, state == "disabled");
                duel.AddCard(CardLocation.MonsterZone, source, 1, 0, (int)CardPosition.FaceUpAttack, id);
                if (state == "protected")
                {
                    duel.AddCard(CardLocation.MonsterZone, Card(Elf, CardLocation.MonsterZone, 1), 1, 5,
                        (int)CardPosition.FaceUpAttack, Elf);
                    Check(source.IsShouldNotBeTarget(), "Elf shields the Branded searcher");
                }
                if (state == "other copy" || state == "disabled")
                    duel.AddCard(CardLocation.MonsterZone, Card(id, CardLocation.MonsterZone, 1), 1, 1,
                        (int)CardPosition.FaceUpAttack, id);
                if (state == "Decree")
                    enemy.SpellZone[0] = Card(RoyalDecree, CardLocation.SpellZone, 1);
                // Springans Kitt has no SetDescription. Its search is the
                // on-field trigger, distinct from its ignition effect in hand.
                ChainWithDescription(source, id == Kitt ? 0 : id * 16);
                var offers = bot.Hand.Where(c => c.Id == Ash || state != "Ash alone" && (c.Id == Veiler || c.Id == Imperm))
                    .ToArray();
                if (state == "reverse")
                    Array.Reverse(offers);
                int choice = ai.OnSelectChain(offers, offers.Select(c => c.Id == Veiler ? Veiler * 16 : 0).ToArray(),
                    new bool[offers.Length]);
                bool useAsh = id == Quem || state == "Ash alone" || state == "protected" || state == "disabled" || state == "Decree";
                int expected = useAsh ? Ash : offers.Any(c => c.Id == Imperm) ? Imperm : Veiler;
                Check(choice >= 0 && offers[choice].Id == expected, "Branded starter response to " + id + " in " + state);
                if (useAsh)
                {
                    Check(!ai.HaveSelectedCards(), "Ash leaves no disabled monster queued");
                    continue;
                }
                var answer = offers[choice];
                ChainWithDescription(answer, expected == Veiler ? Veiler * 16 : 0);
                bot.Hand.Remove(answer);
                var destination = expected == Veiler ? CardLocation.Grave : CardLocation.SpellZone;
                duel.AddCard(destination, answer, 0, 0, (int)CardPosition.FaceUpAttack, expected);
                ai.OnMove(answer, 0, (int)CardLocation.Hand, 0, (int)destination);
                var targets = enemy.GetFaceupMonsters().OrderBy(c => c == source).ToArray();
                Check(Select(HintMsg.Disable, 1, 1, targets).Single() == source && !ai.HaveSelectedCards(),
                    "disable the exact activating searcher in " + state);
                duel.CurrentChainInfo.Last().Targets.Add(source);
                duel.SolvingChainIndex = 2;
                DisableMonster(source);
                ai.OnChainSolved(2);
                Finish(true);
                if (expected == Imperm)
                {
                    bot.SpellZone[0] = null;
                    duel.AddCard(CardLocation.Grave, answer, 0, 0, (int)CardPosition.FaceUpAttack, Imperm);
                    ai.OnMove(answer, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
                }
                if (state == "no Ash")
                    continue;
                // Only act on Branded Fusion once its activation is public.
                ChainWithDescription(enemy.SpellZone[0] = Card(BrandedFusion, CardLocation.SpellZone, 1), 0);
                var remaining = bot.Hand.Where(c => c.Id == Ash).Reverse().ToArray();
                int reply = ai.OnSelectChain(remaining, new int[remaining.Length], new bool[remaining.Length]);
                Check(reply >= 0 && remaining[reply].Id == Ash && !ai.HaveSelectedCards(),
                    "use the saved Ash on Branded Fusion after " + id + " in " + state);
            }
        }
    }

    private static void CalledOnFusionChain()
    {
        const int Called = 24224830, Lollipo = 4215180, Kaleido = 28226490, Merrli = 74078255, Havnis = 37961969;
        const int Reinoheart = 73956664, Sulliek = 74920585, Imperm = 10045474;
        foreach (string state in new[] { "five links", "reversed", "duplicate", "omitted", "gone", "suppressed", "negated",
            "dead column", "adjacent column", "no fusion", "own response" })
        {
            Start();
            duel.Turn = 3;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            DrawHand(Cooky, Lollipo, Lollipo, Called);
            var called = bot.Hand.Last();
            bot.Hand.Remove(called);
            duel.AddCard(CardLocation.SpellZone, called, 0, 2, (int)CardPosition.FaceDownDefence, Called);
            var enemy = duel.Fields[1];
            if (state == "dead column" || state == "adjacent column")
            {
                ChainWithDescription(Card(Imperm, CardLocation.SpellZone, 1), 0);
                duel.SolvingChainIndex = 1;
                ai.OnHintZone(1, state == "dead column" ? 0x400 : 0x200);
                Finish();
            }
            if (state == "suppressed")
            {
                ChainWithDescription(Card(Called, CardLocation.SpellZone), 0);
                duel.SolvingChainIndex = 1;
                var previous = EnemyGrave(Havnis);
                enemy.Graveyard.Remove(previous);
                duel.AddCard(CardLocation.Removed, previous, 1, 0, (int)CardPosition.FaceUpAttack, Havnis);
                ai.OnMove(previous, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
                Finish();
            }
            // Sequence 60. The two Fusion effects sit below Reinoheart's revival
            // and Sulliek's search. Only the set Called is on our field.
            var kaleido = enemy.MonsterZone[0] = Card(Kaleido, CardLocation.MonsterZone, 1);
            Chain(kaleido, 0);
            duel.CurrentChainInfo.Last().Targets.Add(called);
            duel.ChainTargets.Add(called);
            if (state == "duplicate" || state == "gone" || state == "omitted")
                EnemyGrave(Havnis);
            var merrli = EnemyGrave(Merrli);
            var havnis = EnemyGrave(Havnis);
            if (state != "no fusion")
            {
                Chain(merrli, 1);
                Chain(havnis, 1);
            }
            Chain(EnemyGrave(Reinoheart), 1);
            ChainWithDescription(EnemyGrave(Sulliek), 0);
            if (state == "negated")
                duel.NegatedChainIndexList.Add(3);
            if (state == "gone")
            {
                enemy.Graveyard.Remove(havnis);
                duel.AddCard(CardLocation.Removed, havnis, 1, 0, (int)CardPosition.FaceUpAttack, Havnis);
                ai.OnMove(havnis, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
            }
            if (state == "own response")
                ChainWithDescription(Card(14558127, CardLocation.Hand), 0);
            int choice = ai.OnSelectChain(new[] { called }, new[] { 0 }, new bool[1]);
            if (state == "dead column" || state == "no fusion" || state == "own response")
            {
                Check(choice < 0 && !ai.HaveSelectedCards(), "hold Called in " + state);
                continue;
            }
            Check(choice == 0, "chain set Called above Sulliek in " + state);
            called.Position = (int)CardPosition.FaceUpAttack;
            ChainWithDescription(called, 0);
            var offers = enemy.Graveyard.Where(c => c.IsMonster() && (state != "omitted" || c != havnis)).ToList();
            if (state == "reversed")
                offers.Reverse();
            var expected = state == "gone" || state == "omitted" || state == "suppressed" || state == "negated"
                ? merrli : havnis;
            Check(Select(HintMsg.Remove, 1, 1, offers.ToArray()).Single() == expected && !ai.HaveSelectedCards(),
                "Called selects the latest offered live Fusion source in " + state);
        }
    }

    private static void CalledFusionGuards()
    {
        const int Called = 24224830, Merrli = 74078255, Havnis = 37961969, Scheiren = 572850;
        const int MaxxC = 23434538, Ash = 14558127, Necrovalley = 47355498, IronWall = 30459350, Lancea = 34267821;
        foreach (int id in new[] { Merrli, Havnis, Scheiren })
        {
            foreach (string state in new[] { "live", "other effect", "removed", "reset", "Necrovalley", "Iron Wall",
                "Lancea", "spent Called", "Ash" })
            {
                Start();
                duel.Turn = 3;
                duel.Player = state == "Lancea" ? 0 : 1;
                ai.OnNewTurn();
                ai.OnNewPhase();
                var called = bot.SpellZone[2] = new ClientCard(Called, CardLocation.SpellZone, 2,
                    (int)CardPosition.FaceDownDefence) { Controller = 0 };
                var enemy = duel.Fields[1];
                if (state == "Necrovalley")
                    enemy.SpellZone[5] = Card(Necrovalley, CardLocation.SpellZone, 1);
                if (state == "Iron Wall")
                    enemy.SpellZone[0] = Card(IronWall, CardLocation.SpellZone, 1);
                if (state == "Lancea")
                {
                    Chain(Card(Lancea, CardLocation.Hand, 1), 1);
                    Finish();
                }
                var other = EnemyGrave(id);
                var live = EnemyGrave(id);
                if (state == "other effect")
                    Chain(Card(id, id == Merrli ? CardLocation.MonsterZone : CardLocation.Hand, 1), 0);
                else
                    Chain(live, 1);
                if (state == "removed")
                {
                    enemy.Graveyard.Remove(live);
                    duel.AddCard(CardLocation.Removed, live, 1, 0, (int)CardPosition.FaceUpAttack, id);
                    ai.OnMove(live, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
                }
                if (state == "reset")
                {
                    Finish(true);
                    ChainWithDescription(EnemyGrave(74920585), 0);
                }
                if (state == "spent Called")
                {
                    ChainWithDescription(bot.SpellZone[0] = Card(Called, CardLocation.SpellZone), 0);
                    duel.CurrentChainInfo.Last().Targets.Add(live);
                    ChainWithDescription(EnemyGrave(73642296), 0);
                }
                var expected = live;
                if (state == "Ash")
                {
                    Chain(Card(MaxxC, CardLocation.Hand), 0);
                    expected = EnemyGrave(Ash);
                    ChainWithDescription(expected, 0);
                }
                // Banish locks exercise the predicate defensively. A real prompt
                // is required for activation, and the host can omit it entirely.
                int choice = ai.OnSelectChain(new[] { called }, new[] { 0 }, new bool[1]);
                if (state != "live" && state != "Ash")
                {
                    Check(choice < 0 && !ai.HaveSelectedCards(), "do not target " + id + " in " + state);
                    continue;
                }
                Check(choice == 0, "activate Called for " + id + " in " + state);
                called.Position = (int)CardPosition.FaceUpAttack;
                ChainWithDescription(called, 0);
                var offers = state == "Ash" ? new[] { other, live, expected } : new[] { other, live };
                Check(Select(HintMsg.Remove, 1, 1, offers).Single() == expected && !ai.HaveSelectedCards(),
                    "keep the correct Called target for " + id + " in " + state);
            }
        }
    }

    private static void CalledOnPaidHerald()
    {
        const int Called = 24224830, MacroCosmos = 30241314, Necrovalley = 47355498, Acroquey = 93360904;
        foreach (string state in new[] { "Cupsy", "Snatchy", "redirected", "disabled starter", "Necrovalley",
            "quick Synchro", "ritual search", "already Called" })
        {
            bool snatchy = state == "Snatchy" || state == "quick Synchro";
            Start(snatchy ? Snatchy : Cupsy);
            duel.Turn = 2;
            ai.OnNewPhase();
            DrawHand(Called, 10045474);
            var called = bot.Hand[0];
            var enemy = duel.Fields[1];
            var marcher = Card(Marcher, CardLocation.Grave, 1);
            enemy.Graveyard.Add(marcher);
            if (state == "already Called")
            {
                ChainWithDescription(Card(Called, CardLocation.SpellZone, 1), 0);
                duel.SolvingChainIndex = 1;
                var previous = SpentSynchro(Herald);
                bot.Graveyard.Remove(previous);
                duel.AddCard(CardLocation.Removed, previous, 0, 0, (int)CardPosition.FaceUpAttack, Herald);
                ai.OnMove(previous, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
                Finish();
            }
            if (state == "redirected")
                enemy.SpellZone[0] = Card(MacroCosmos, CardLocation.SpellZone, 1);
            if (state == "Necrovalley")
                enemy.SpellZone[5] = Card(Necrovalley, CardLocation.SpellZone, 1);
            if (state == "disabled starter")
                bot.MonsterZone[0] = Card(Cupsy, CardLocation.MonsterZone, 0, true);
            if (state == "quick Synchro")
            {
                bot.MonsterZone[1] = Card(Marshmao, CardLocation.MonsterZone);
                bot.LifePoints -= 100;
            }
            var herald = enemy.MonsterZone[0] = Card(Herald, CardLocation.MonsterZone, 1);
            if (state != "ritual search")
            {
                Chain(bot.MonsterZone[0], state == "Snatchy" ? 0 : 1);
                Chain(herald, 0);
            }
            enemy.MonsterZone[0] = null;
            var destination = state == "redirected" ? CardLocation.Removed : CardLocation.Grave;
            duel.AddCard(destination, herald, 1, 0, (int)CardPosition.FaceUpAttack, Herald);
            ai.OnMove(herald, 1, (int)CardLocation.MonsterZone, 1, (int)destination);
            if (state == "ritual search")
                Chain(herald, 1);
            int pick = ai.OnSelectChain(new[] { called }, new[] { 0 }, new[] { false });
            if (state != "Cupsy" && state != "Snatchy")
            {
                Check(pick < 0 && !ai.HaveSelectedCards(), "hold Called against Herald in " + state);
                continue;
            }
            Check(pick == 0, "protect " + state + " from Herald after its tribute");
            bot.Hand.Remove(called);
            duel.AddCard(CardLocation.SpellZone, called, 0, 0, (int)CardPosition.FaceUpAttack, Called);
            ChainWithDescription(called, 0);
            var offers = snatchy ? new[] { herald, marcher } : new[] { marcher, herald };
            Check(Select(HintMsg.Remove, 1, 1, offers).Single() == herald && !ai.HaveSelectedCards(),
                "Called targets the tributed Herald for " + state);
            duel.CurrentChainInfo.Last().Targets.Add(herald);
            duel.SolvingChainIndex = 3;
            enemy.Graveyard.Remove(herald);
            duel.AddCard(CardLocation.Removed, herald, 1, 0, (int)CardPosition.FaceUpAttack, Herald);
            ai.OnMove(herald, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
            ai.OnChainSolved(3);
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(2);
            ai.OnChainSolved(2);
            duel.SolvingChainIndex = 1;
            var preferred = Card(snatchy ? Mignon : Surprise, CardLocation.Deck);
            Check(Select(snatchy ? HintMsg.ToField : HintMsg.AddToHand, 1, 1,
                Card(snatchy ? Acroquey : Cooky, CardLocation.Deck), preferred).Single() == preferred,
                "resolve protected " + state + " after Called");
            Finish();
            bot.SpellZone[0] = null;
            duel.AddCard(CardLocation.Grave, called, 0, 0, (int)CardPosition.FaceUpAttack, Called);

            // Probe a later Herald offer directly, independent of the summon planner.
            bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Herald));
            var own = bot.MonsterZone[1] = Card(Herald, CardLocation.MonsterZone);
            for (int turn = 2; turn <= 4; turn++)
            {
                if (turn > 2)
                {
                    duel.Turn = turn;
                    duel.Player = turn % 2;
                    ai.OnNewTurn();
                    ai.OnNewPhase();
                }
                Chain(Card(Cupsy, CardLocation.MonsterZone, 1), 1);
                Check(Accept(own, 0) == (turn == 4), "Called suppression on own Herald on turn " + turn);
                Finish();
            }
        }
    }

    private static void HeraldAfterCalled()
    {
        const int Called = 24224830, Ash = 14558127;
        foreach (bool cancel in new[] { false, true })
        {
            foreach (string state in new[] { "Marcher", "Sorrowcat", "two partners", "alternative", "expires tonight",
                "expired", "other name", "negated spell" })
            {
                if (state == "alternative")
                    Start(LollipoWay, Cupsy, Marshmao);
                else if (state == "two partners")
                    Start(CupsyWay, Marshmao, Cooky);
                else
                    Start(state == "Sorrowcat" ? Sorrowcat : Marcher, Marshmao);
                bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == bot.MonsterZone[0].Id));
                duel.Turn = state == "expires tonight" ? 3 : state == "expired" ? 2 : 4;
                duel.Player = duel.Turn % 2;
                ai.OnNewPhase();
                var enemy = duel.Fields[1];
                var target = Card(state == "other name" ? Ash : Herald, CardLocation.Grave, 1);
                enemy.Graveyard.Add(target);
                var called = bot.SpellZone[0] = Card(Called, CardLocation.SpellZone);
                ChainWithDescription(called, 0);
                duel.CurrentChainInfo.Last().Targets.Add(target);
                if (state != "negated spell")
                {
                    duel.SolvingChainIndex = 1;
                    enemy.Graveyard.Remove(target);
                    duel.AddCard(CardLocation.Removed, target, 1, 0, (int)CardPosition.FaceUpAttack, target.Id);
                    ai.OnMove(target, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
                }
                Finish(state == "negated spell");
                bot.SpellZone[0] = null;
                duel.AddCard(CardLocation.Grave, called, 0, 0, (int)CardPosition.FaceUpAttack, Called);
                while (duel.Turn < 4)
                {
                    duel.Turn++;
                    duel.Player = duel.Turn % 2;
                    ai.OnNewTurn();
                }
                duel.Phase = DuelPhase.Main2;
                ai.OnNewPhase();
                if (cancel)
                    ((System.Threading.CancellationTokenSource)PlannerField("_lifetime")).Cancel();
                string path = state + (cancel ? " without planner" : " with planner");
                int chosen = state == "alternative" ? Special(Herald, Marcher) : Special(Herald);
                if (state == "alternative")
                {
                    Check(chosen == Marcher, "keep Marcher as an " + path);
                    Check(Select(HintMsg.SynchroMaterial, 1, 1, bot.MonsterZone[2], bot.MonsterZone[1]).Single().Id == Cupsy,
                        "preserve Marshmao in the Marcher " + path);
                }
                else if (state == "Marcher" || state == "Sorrowcat" || state == "two partners")
                    Check(chosen == 0 && !ai.HaveSelectedCards(), "save materials under fresh Called from " + path);
                else
                    Check(chosen == Herald, "summon Herald when live next turn in " + path);
                Check((PlannerCounter("_searchCount") > 0) != cancel, "exercise requested path in " + path);
            }
        }
    }

    private static void ImpermBeforeHerald()
    {
        const int Imperm = 10045474, Called = 24224830, RaiOh = 71564252, Kristya = 59509952;
        foreach (string state in new[] { "09", "25", "15", "disabled", "under Elf", "outside Elf",
            "Rai-Oh", "Kristya", "no starter", "already Called", "reactive" })
        {
            Start();
            duel.Turn = 2;
            ai.OnNewPhase();
            DrawHand(state == "no starter" ? 97268402 : Cupsy,
                state == "09" ? Marshmao : state == "15" ? Called : Assist, Imperm);
            var imperm = bot.Hand[2];
            var enemy = duel.Fields[1];
            if (state == "already Called")
            {
                ChainWithDescription(Card(Called, CardLocation.SpellZone, 1), 0);
                duel.SolvingChainIndex = 1;
                var previous = SpentSynchro(Herald);
                bot.Graveyard.Remove(previous);
                duel.AddCard(CardLocation.Removed, previous, 0, 0, (int)CardPosition.FaceUpAttack, Herald);
                ai.OnMove(previous, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
                Finish();
            }
            var herald = Card(Herald, CardLocation.MonsterZone, 1, state == "disabled");
            duel.AddCard(CardLocation.MonsterZone, herald, 1, state == "outside Elf" ? 1 : 0,
                (int)CardPosition.FaceUpAttack, Herald);
            bool elf = state == "under Elf" || state == "outside Elf";
            bool mirror = state == "09" || state == "25" || state == "15";
            int otherId = elf ? Elf : state == "Rai-Oh" ? RaiOh : state == "Kristya" ? Kristya
                : state == "reactive" ? Cupsy : mirror ? LollipoWay : CookyWay;
            var other = Card(otherId, CardLocation.MonsterZone, 1, mirror);
            duel.AddCard(CardLocation.MonsterZone, other, 1, elf ? 5 : 2, (int)CardPosition.FaceUpAttack, otherId);
            if (elf)
                Check(herald.IsShouldNotBeTarget() == (state == "under Elf"), "check Elf arrow in " + state);
            if (state == "15")
            {
                enemy.Graveyard.Add(Card(Marcher, CardLocation.Grave, 1));
                other = enemy.MonsterZone[3] = Card(CookyWay, CardLocation.MonsterZone, 1);
                other.Sequence = 3;
            }
            if (state == "reactive")
            {
                duel.Player = 1;
                Chain(other, 1);
                Check(ai.OnSelectChain(new[] { imperm }, new[] { 0 }, new[] { false }) == 0,
                    "react to opposing Cupsy while Herald is present");
            }
            else
            {
                var main = Idle(true);
                if (state != "no starter")
                    main.SummonableCards.Add(bot.Hand[0]);
                if (state == "09" || state == "15")
                {
                    main.ActivableIndexes.Add(0);
                    main.ActivableCards.Add(bot.Hand[1]);
                    main.ActivableDescs.Add(state == "09" ? Marshmao * 16 : 0);
                }
                int index = main.ActivableCards.Count;
                main.ActivableIndexes.Add(index);
                main.ActivableCards.Add(imperm);
                main.ActivableDescs.Add(0);
                var action = ai.OnSelectIdleCmd(main);
                if (state == "disabled" || state == "under Elf" || state == "no starter" || state == "already Called")
                {
                    Check(action.Action != MainPhaseAction.MainAction.Activate && !ai.HaveSelectedCards(),
                        "preserve hand Impermanence in " + state);
                    continue;
                }
                Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == index,
                    "use hand Impermanence before committing Cupsy in " + state);
            }
            bot.Hand.Remove(imperm);
            duel.AddCard(CardLocation.SpellZone, imperm, 0, 0, (int)CardPosition.FaceUpAttack, Imperm);
            ChainWithDescription(imperm, 0);
            // Marcher's revived Lollipo Way is disabled and is never offered.
            bool preferOther = state == "Rai-Oh" || state == "Kristya" || state == "reactive";
            var offers = other.IsDisabled() ? new[] { herald }
                : preferOther ? new[] { herald, other } : new[] { other, herald };
            Check(Select(HintMsg.Disable, 1, 1, offers).Single() == (preferOther ? other : herald)
                && !ai.HaveSelectedCards(), "choose the live Impermanence target in " + state);
        }
    }

    private static void SpareMignonBeforeHerald()
    {
        const int Imperm = 10045474, Called = 24224830, Veiler = 97268402, RaiOh = 71564252, Kristya = 59509952;
        const int Necrovalley = 47355498, MacroCosmos = 30241314, AntiSpell = 58921041;
        foreach (string state in new[] { "mirror", "reversed", "one Mignon", "empty hand", "Called", "Cooky",
            "no normal", "no Snatchy", "Mignon spent", "Anti-Spell", "Macro Cosmos", "Necrovalley",
            "occupied", "Rai-Oh", "Kristya" })
        {
            Start();
            duel.Turn = 2;
            ai.OnNewPhase();
            DrawHand(state == "Cooky" ? Cooky : Cupsy, Mignon, state == "one Mignon" ? Veiler : Mignon,
                state == "Called" ? Called : Assist, Imperm, Veiler);
            var veiler = bot.Hand.Last();
            bot.Hand.Remove(veiler);
            duel.AddCard(CardLocation.Grave, veiler, 0, 0, (int)CardPosition.FaceUpAttack, Veiler);
            var starter = bot.Hand[0];
            var imperm = bot.Hand[4];
            var enemy = duel.Fields[1];
            // Only public counts and zones from the two mirrors before our first action.
            if (state != "empty hand")
                for (int i = 0; i < 3; i++)
                    enemy.Hand.Add(new ClientCard(0, CardLocation.Hand, i, 0) { Controller = 1 });
            enemy.SpellZone[0] = new ClientCard(0, CardLocation.SpellZone, 0,
                (int)CardPosition.FaceDownDefence) { Controller = 1 };
            enemy.SpellZone[5] = Card(state == "Necrovalley" ? Necrovalley : Mignon, CardLocation.SpellZone, 1);
            enemy.Graveyard.Add(Card(Marcher, CardLocation.Grave, 1));
            var herald = enemy.MonsterZone[0] = Card(Herald, CardLocation.MonsterZone, 1);
            enemy.MonsterZone[1] = Card(LollipoWay, CardLocation.MonsterZone, 1, true);
            if (state == "Anti-Spell" || state == "Macro Cosmos")
                enemy.SpellZone[1] = Card(state == "Anti-Spell" ? AntiSpell : MacroCosmos, CardLocation.SpellZone, 1);
            if (state == "no Snatchy")
                foreach (var snatchy in bot.ExtraDeck.Where(c => c.Id == Snatchy).ToList())
                    bot.ExtraDeck.Remove(snatchy);
            if (state == "occupied")
            {
                enemy.MonsterZone[5] = Card(Snatchy, CardLocation.MonsterZone, 1);
                enemy.MonsterZone[6] = Card(Kagari, CardLocation.MonsterZone, 1);
                enemy.MonsterZone[5].Sequence = 5;
                enemy.MonsterZone[6].Sequence = 6;
            }
            if (state == "Mignon spent")
            {
                // Surprise can return the field copy, but its revival remains spent.
                Chain(Card(Mignon, CardLocation.SpellZone), 1);
                Finish(true);
            }
            bool locked = state == "Rai-Oh" || state == "Kristya";
            if (locked)
                enemy.MonsterZone[2] = Card(state == "Rai-Oh" ? RaiOh : Kristya, CardLocation.MonsterZone, 1);
            var main = Idle(true);
            if (state != "no normal")
                main.SummonableCards.Add(starter);
            var spells = bot.Hand.Where(c => c.Id == Imperm || c.Id == Called
                || (c.Id == Mignon && state != "Anti-Spell")).ToList();
            if (state == "reversed")
                spells.Reverse();
            foreach (var spell in spells)
            {
                main.ActivableIndexes.Add(main.ActivableCards.Count);
                main.ActivableCards.Add(spell);
                main.ActivableDescs.Add(0);
            }
            var action = ai.OnSelectIdleCmd(main);
            if (state == "mirror" || state == "reversed")
            {
                Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 0
                    && !ai.HaveSelectedCards(), "lead with Cupsy while holding both Mignons in " + state);
                bot.Hand.Remove(starter);
                var cupsy = bot.MonsterZone[0] = Card(Cupsy, CardLocation.MonsterZone);
                ai.OnMove(cupsy, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
                duel.LastSummonPlayer = 0;
                ai.OnSummoning();
                Chain(cupsy, 1);
                Finish(true);
                Check(Special(true, Snatchy) == Snatchy, "continue through Snatchy after Cupsy is negated in " + state);
                continue;
            }
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == spells.IndexOf(imperm),
                "preserve the early Impermanence window in " + state);
            bot.Hand.Remove(imperm);
            duel.AddCard(CardLocation.SpellZone, imperm, 0, 0, (int)CardPosition.FaceUpAttack, Imperm);
            ChainWithDescription(imperm, 0);
            var offers = locked ? new[] { herald, enemy.MonsterZone[2] } : new[] { herald };
            Check(Select(HintMsg.Disable, 1, 1, offers).Single() == offers.Last() && !ai.HaveSelectedCards(),
                "target the relevant live threat in " + state);
        }
    }

    private static void ClearVisibleLock()
    {
        foreach (int threat in new[] { 7894706, 42009836, 59509952, 47084486, 15291624, 71564252 })
        {
            for (int scenario = 0; scenario < 3; scenario++)
            {
                Start();
                duel.Turn = 2;
                DrawHand(Cupsy, 10045474, 24224830, 14558127, 97268402);
                ClientCard cupsy = bot.Hand[0], imperm = bot.Hand[1];
                var target = duel.Fields[1].MonsterZone[0] = Card(threat, CardLocation.MonsterZone, 1, scenario == 1);
                var other = duel.Fields[1].MonsterZone[1] = Card(41999284, CardLocation.MonsterZone, 1);
                other.Sequence = 1;
                if (scenario == 2)
                    bot.SpellZone[0] = Card(Mignon, CardLocation.SpellZone);
                var main = Idle(true);
                main.SummonableCards.Add(cupsy);
                if (scenario != 2)
                {
                    foreach (var spell in new[] { bot.Hand[2], imperm })
                    {
                        main.ActivableIndexes.Add(main.ActivableCards.Count);
                        main.ActivableCards.Add(spell);
                        main.ActivableDescs.Add(0);
                    }
                }
                var answer = ai.OnSelectIdleCmd(main);
                if (scenario != 0)
                {
                    Check(answer.Action != MainPhaseAction.MainAction.Activate && !ai.HaveSelectedCards(),
                        "skip unavailable or unnecessary Impermanence");
                    continue;
                }
                Check(answer.Action == MainPhaseAction.MainAction.Activate && answer.Index == 1,
                    "use Impermanence before committing a starter into " + threat);
                bot.Hand.Remove(imperm);
                Chain(bot.SpellZone[0] = Card(10045474, CardLocation.SpellZone), 0);
                Check(Select(HintMsg.Disable, 1, 1, other, target).Single() == target,
                    "target the visible lock before Linkuriboh");
                Finish();
            }
        }
    }

    private static void CompetingLocks()
    {
        const int Colossus = 15291624, RaiOh = 71564252, Phantasmal = 7894706, Kristya = 59509952;
        foreach (int search in new[] { Colossus, RaiOh })
        {
            foreach (int blocker in new[] { Phantasmal, Kristya })
            {
                Start();
                duel.Turn = 2;
                DrawHand(Cupsy, 10045474, 24224830, 14558127, 97268402);
                var lockCard = duel.Fields[1].MonsterZone[0] = Card(search, CardLocation.MonsterZone, 1);
                var danger = duel.Fields[1].MonsterZone[1] = Card(blocker, CardLocation.MonsterZone, 1);
                danger.Sequence = 1;
                var main = Idle(true);
                main.SummonableCards.Add(bot.Hand[0]);
                main.ActivableIndexes.Add(0);
                main.ActivableCards.Add(bot.Hand[1]);
                main.ActivableDescs.Add(0);
                Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate,
                    "use the hand trap before losing its window");
                bot.Hand.RemoveAt(1);
                Chain(bot.SpellZone[0] = Card(10045474, CardLocation.SpellZone), 0);
                Check(Select(HintMsg.Disable, 1, 1, lockCard, danger).Single() == danger,
                    "prioritize a Special Summon lock or Phantasmal over a search lock");
                Finish();
            }
        }
    }

    private static void EtudeMaterials()
    {
        const int Etude = 45675980, DisPater = 27572350, IronWall = 30459350;
        for (int scenario = 0; scenario < 6; scenario++)
        {
            Start(Snatchy, Cooky);
            var enemy = duel.Fields[1];
            if (scenario != 0)
                enemy.SpellZone[0] = Card(Etude, CardLocation.SpellZone, 1);
            if (scenario != 1)
                enemy.MonsterZone[0] = Card(DisPater, CardLocation.MonsterZone, 1);
            if (scenario == 2)
                enemy.MonsterZone[0].Position = (int)CardPosition.FaceDownDefence;
            if (scenario == 3)
                bot.SpellZone[0] = Card(IronWall, CardLocation.SpellZone);
            if (scenario == 4)
            {
                bot.Graveyard.Add(Card(Cupsy, CardLocation.Grave));
                bot.Graveyard.Add(Card(Marshmao, CardLocation.Grave));
            }
            Check((Special(LollipoWay) == LollipoWay) == (scenario != 5),
                "Lollipo needs two real graveyard targets after Etude redirects materials in case " + scenario);
        }
    }

    private static object PlannerField(string name)
    {
        return typeof(YummyExecutor).GetField(name,
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(ai.Executor);
    }

    private static void ExpireAfterCommit()
    {
        var slots = (System.Threading.SemaphoreSlim)typeof(YummyExecutor).GetField("SearchSlots",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        int available = slots.CurrentCount;
        foreach (bool cancel in new[] { false, true })
        {
            Start();
            DrawHand(Cupsy, 27204311, 14558127, 97268402, 24224830);
            var first = Idle();
            first.SummonableCards.Add(bot.Hand[0]);
            Check(ai.OnSelectIdleCmd(first).Action == MainPhaseAction.MainAction.Summon
                && PlannerField("_expected") != null && PlannerField("_pending") != null,
                "a planned Cupsy summon precedes the blocked packet");
            bot.Hand.RemoveAt(0);
            var cupsy = bot.MonsterZone[0] = Card(Cupsy, CardLocation.MonsterZone);
            ai.OnMove(cupsy, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            Chain(cupsy, 0);
            var surprise = Card(Surprise, CardLocation.Deck);
            Check(Select(HintMsg.AddToHand, 1, 1, surprise).Single() == surprise, "resolve Cupsy before the next packet");
            surprise.Location = CardLocation.Hand;
            bot.Hand.Add(surprise);
            Finish();
            int searches = PlannerCounter("_searchCount");
            var second = Idle();
            foreach (var snatchy in bot.ExtraDeck.Where(c => c.Id == Snatchy))
            {
                snatchy.ActionIndex[1] = second.SpecialSummonableCards.Count;
                second.SpecialSummonableCards.Add(snatchy);
            }
            var lifetime = (System.Threading.CancellationTokenSource)PlannerField("_lifetime");
            int held = 0;
            try
            {
                while (slots.Wait(0))
                    held++;
                if (cancel)
                    lifetime.CancelAfter(10);
                var pick = ai.OnSelectIdleCmd(second);
                Check(pick.Action == MainPhaseAction.MainAction.SpSummon && PlannerCounter("_searchCount") == searches,
                    "use the offered Snatchy through the tactical fallback");
                Check(PlannerField("_expected") == null && PlannerField("_pending") == null,
                    "an expired packet cannot keep Cupsy's predicted board or prompts");
                if (cancel)
                    Check(lifetime.IsCancellationRequested, "cancel while waiting for capacity");
            }
            finally
            {
                if (held > 0)
                    slots.Release(held);
            }
            Check(slots.CurrentCount == available, "restore every held search slot");
        }
    }

    private static void OpponentTurnSearch()
    {
        const int Nibiru = 27204311;
        foreach (int starter in new[] { Cooky, Cupsy })
        {
            Start(CupsyWay);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            bot.SpellZone[5] = Card(Mignon, CardLocation.SpellZone);
            var snatchy = Card(Snatchy, CardLocation.Grave);
            var spent = Card(starter, CardLocation.Grave);
            bot.Graveyard.Add(snatchy);
            bot.Graveyard.Add(spent);
            DrawHand(Nibiru, 97268402);
            var way = bot.MonsterZone[0];
            Chain(way, 0);
            duel.SolvingChainIndex = 1;
            int missing = starter == Cooky ? Cupsy : Cooky;
            var pair = Select(HintMsg.AddToHand, 2, 2, Card(Cupsy, CardLocation.Deck),
                Card(Cooky, CardLocation.Deck), Card(Marshmao, CardLocation.Deck));
            Check(pair.Any(c => c.Id == missing) && pair.Any(c => c.Id == Marshmao),
                "find the missing name and Marshmao during the opposing Main Phase");
            foreach (var card in pair)
            {
                card.Location = CardLocation.Hand;
                bot.Hand.Add(card);
            }
            var payment = Select(HintMsg.Discard, 1, 1, bot.Hand.ToArray()).Single();
            Check(payment.Id == missing, "prepare a live graveyard pair without discarding Nibiru");
            bot.Hand.Remove(payment);
            payment.Location = CardLocation.Grave;
            bot.Graveyard.Add(payment);
            Finish();

            // The first return enables Cupsy's draw and another quick Synchro.
            var threat = duel.Fields[1].MonsterZone[0] = Card(20001443, CardLocation.MonsterZone, 1);
            Chain(threat, 0);
            Chain(way, 1);
            bot.MonsterZone[0] = null;
            way.Location = CardLocation.Extra;
            duel.SolvingChainIndex = 2;
            var revive = Select(HintMsg.SpSummon, 1, 2, bot.Graveyard.ToArray());
            Check(revive.Count == 2 && revive.Contains(snatchy) && revive.Any(c => c.Id == Cupsy),
                "first revive Snatchy and Cupsy with Cooky available for the next return");
            foreach (var card in revive)
                bot.Graveyard.Remove(card);
            var cupsy = bot.MonsterZone[0] = Card(Cupsy, CardLocation.MonsterZone);
            bot.MonsterZone[1] = Card(Snatchy, CardLocation.MonsterZone);
            bot.MonsterZone[1].Sequence = 1;
            ai.OnChainSolved(2);
            Finish();
            Chain(cupsy, 1);
            duel.SolvingChainIndex = 1;
            Check(ai.OnSelectYesNo(Cupsy * 16 + 2), "draw when the next Way can already return Cooky");
            Finish();

            bot.Graveyard.Add(Card(Cupsy, CardLocation.Grave));
            bot.Graveyard.Add(snatchy);
            bot.MonsterZone[1] = null;
            var next = bot.MonsterZone[0] = Card(CookyWay, CardLocation.MonsterZone);
            var search = duel.Fields[1].MonsterZone[0] = Card(69248256, CardLocation.MonsterZone, 1);
            Chain(search, 0);
            Chain(next, 1);
            bot.MonsterZone[0] = null;
            next.Location = CardLocation.Extra;
            duel.SolvingChainIndex = 2;
            revive = Select(HintMsg.SpSummon, 1, 2, bot.Graveyard.ToArray());
            Check(revive.Count == 2 && revive.Contains(snatchy) && revive.Any(c => c.Id == Cooky),
                "keep a Quick Synchro alongside Cooky's removal");
            ai.OnChainSolved(2);
            Finish();
        }

        for (int unavailable = 0; unavailable < 4; unavailable++)
        {
            Start(CupsyWay);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            bot.Graveyard.Add(Card(Cooky, CardLocation.Grave));
            if (unavailable != 0)
            {
                bot.Graveyard.Add(Card(Snatchy, CardLocation.Grave));
            }
            if (unavailable == 2)
                bot.LifePoints = 100;
            if (unavailable == 3)
                bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == CookyWay));
            if (unavailable == 1)
            {
                Chain(Card(91800273, CardLocation.Grave, 1), 0);
                Finish();
            }
            DrawHand(Nibiru, Cupsy, Marshmao);
            Chain(bot.MonsterZone[0], 0);
            duel.SolvingChainIndex = 1;
            Check(Select(HintMsg.Discard, 1, 1, bot.Hand.ToArray()).Single().Id != Cupsy,
                "do not abandon Cupsy if its graveyard return is unavailable");
            Finish();
        }
    }

    private static void QuickSynchroWindow()
    {
        foreach (string state in new[] { "main", "battle", "main 2", "end", "search lock", "spent Cupsy", "spent flip", "token" })
        {
            Start(CupsyWay);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            duel.Phase = state == "end" ? DuelPhase.End : state == "battle" ? DuelPhase.BattleStep
                : state == "main 2" ? DuelPhase.Main2 : DuelPhase.Main1;
            ai.OnNewPhase();
            if (state == "spent Cupsy" || state == "spent flip")
            {
                Chain(Card(state == "spent Cupsy" ? Cupsy : CookyWay, CardLocation.MonsterZone), 0);
                Finish(true);
            }
            int enemy = state == "search lock" ? 71564252 : state == "token" ? 27204312 : 20001443;
            duel.Fields[1].MonsterZone[0] = Card(enemy, CardLocation.MonsterZone, 1);
            foreach (int name in new[] { Cooky, Snatchy, Cupsy })
                bot.Graveyard.Add(Card(name, CardLocation.Grave));
            var way = bot.MonsterZone[0];
            Chain(Card(23434538, CardLocation.Grave, 1), 0);
            Chain(way, 1);
            bot.MonsterZone[0] = null;
            way.Location = CardLocation.Extra;
            duel.SolvingChainIndex = 2;
            var picks = Select(HintMsg.SpSummon, 1, 2, bot.Graveyard.ToArray());
            bool window = state == "main" || state == "battle" || state == "main 2";
            Check(window ? picks.Any(c => c.Id == Cupsy) && picks.Any(c => c.Id == Snatchy)
                : picks.Any(c => c.Id == Cooky), "use Cooky immediately when Quick Synchro is unavailable in " + state);
            ai.OnChainSolved(2);
            Finish();
        }
    }

    private static void CupsyDrawUnderSearchLock()
    {
        const int RaiOh = 71564252, Colossus = 15291624, Droll = 94145021;
        foreach (int block in new[] { RaiOh, Colossus })
        {
            Start(Cupsy);
            ai.OnNewPhase();
            duel.Fields[1].MonsterZone[0] = Card(block, CardLocation.MonsterZone, 1);
            var cupsy = bot.MonsterZone[0];
            // These are predicate guards only. A Normal Summon cannot earn
            // Cupsy's draw, and the core offers neither choice under Droll.
            var trigger = ai.Executor.Executors.Single(e => e.CardId == Cupsy && e.Type == ExecutorType.Activate);
            ai.Executor.SetCard(ExecutorType.Activate, cupsy, Cupsy * 16 + 1);
            Check(!trigger.Func(), "no draw from a normal Cupsy under " + block);
            Chain(Card(Droll, CardLocation.Grave, 1), 0);
            Finish();
            cupsy.IsSpecialSummoned = true;
            ai.Executor.SetCard(ExecutorType.Activate, cupsy, Cupsy * 16 + 1);
            Check(!trigger.Func(), "Droll also prevents drawing under " + block);
            duel.Turn++;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            // A Synchro revival makes the draw-only trigger legal. There
            // is no +2 yes/no prompt when the search is unavailable.
            cupsy = bot.MonsterZone[0] = Card(Cupsy, CardLocation.MonsterZone);
            cupsy.IsSpecialSummoned = true;
            foreach (int offset in new[] { 0, 2 })
            {
                ai.Executor.SetCard(ExecutorType.Activate, cupsy, Cupsy * 16 + offset);
                Check(!trigger.Func(), "only Cupsy's summon trigger can draw under " + block);
            }
            Check(block == RaiOh ? Accept(cupsy, 1) : ai.OnSelectEffectYn(cupsy, -1),
                "take Cupsy's offered draw after Droll expires under " + block);
            Check(!ai.HaveSelectedCards(), "draw-only Cupsy leaves no search selection");

            Start(LollipoWay);
            duel.Fields[1].MonsterZone[0] = Card(block, CardLocation.MonsterZone, 1);
            Chain(bot.MonsterZone[0], 0);
            duel.SolvingChainIndex = 1;
            var materials = Select(HintMsg.SpSummon, 2, 2, Card(Cooky, CardLocation.Grave),
                Card(Marshmao, CardLocation.Grave), Card(Cupsy, CardLocation.Grave));
            Check(materials.All(c => c.Id != Cooky), "Lollipo Way still revives negated materials");
            Finish();
            cupsy = bot.MonsterZone[1] = Card(Cupsy, CardLocation.MonsterZone, 0, true);
            cupsy.Sequence = 1;
            cupsy.IsSpecialSummoned = true;
            Check(!Accept(cupsy, 1), "decline the negated Cupsy trigger under " + block);
        }

        foreach (string state in new[] { "Droll", "Cooky", "Marshmao", "both" })
        {
            Start(CupsyWay);
            duel.Player = 1;
            duel.Turn = 4;
            ai.OnNewTurn();
            if (state == "Droll")
            {
                Chain(Card(Droll, CardLocation.Grave, 1), 0);
                Finish();
            }
            duel.Fields[1].MonsterZone[0] = Card(RaiOh, CardLocation.MonsterZone, 1);
            int partner = state == "Marshmao" ? Marshmao : Cooky;
            foreach (int id in new[] { state == "both" ? Marshmao : LollipoWay, Cupsy, partner })
                bot.Graveyard.Add(Card(id, CardLocation.Grave));
            var way = bot.MonsterZone[0];
            Chain(Card(23434538, CardLocation.Grave, 1), 0);
            Chain(way, 1);
            bot.MonsterZone[0] = null;
            way.Location = CardLocation.Extra;
            duel.SolvingChainIndex = 2;
            var pair = Select(HintMsg.SpSummon, 1, 2, bot.Graveyard.ToArray());
            int second = state == "Droll" ? LollipoWay : state == "both" ? Marshmao : Cupsy;
            Check(pair.Any(c => c.Id == partner) && pair.Any(c => c.Id == second),
                "revive a live Cupsy draw behind removal and Assist under " + state);
            ai.OnChainSolved(2);
            Finish();
        }
    }

    private static void CupsyAtResolution()
    {
        const int BookOfMoon = 14087893, CallOfTheHaunted = 97077563, Kristya = 59509952;
        foreach (string state in new[] { "main", "battle", "end", "only token", "set Cupsy", "spare partner",
            "set threat", "disabled Kristya", "revived Kristya" })
        {
            Start(Snatchy, Cupsy);
            duel.Turn = 4;
            duel.Player = 1;
            duel.Phase = state == "end" ? DuelPhase.End : state == "battle" ? DuelPhase.BattleStep : DuelPhase.Main1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            bot.Graveyard.Add(Card(Cooky, CardLocation.Grave));
            var cupsy = bot.MonsterZone[1];
            var enemy = duel.Fields[1];
            var threat = enemy.MonsterZone[0] = Card(state == "only token" ? 27204312 : 27204311,
                CardLocation.MonsterZone, 1);
            if (state == "spare partner")
            {
                bot.MonsterZone[2] = Card(Marshmao, CardLocation.MonsterZone);
                bot.MonsterZone[2].Sequence = 2;
            }
            if (state == "disabled Kristya")
            {
                enemy.MonsterZone[1] = Card(Kristya, CardLocation.MonsterZone, 1, true);
                enemy.MonsterZone[1].Sequence = 1;
            }

            // Cupsy was revived by a Way. The draw decision comes after CL2.
            Chain(cupsy, 1);
            if (state == "set Cupsy" || state == "spare partner" || state == "set threat")
            {
                Chain(enemy.SpellZone[0] = Card(BookOfMoon, CardLocation.SpellZone, 1), 0);
                duel.CurrentChainInfo.Last().Targets.Add(state == "set threat" ? threat : cupsy);
                duel.SolvingChainIndex = 2;
                if (state == "set threat")
                    enemy.MonsterZone[0] = Card(0, CardLocation.MonsterZone, 1);
                (state == "set threat" ? enemy.MonsterZone[0] : cupsy).Position = (int)CardPosition.FaceDownDefence;
                ai.OnChainSolved(2);
            }
            if (state == "revived Kristya")
            {
                var kristya = Card(Kristya, CardLocation.Grave, 1);
                enemy.Graveyard.Add(kristya);
                Chain(enemy.SpellZone[0] = Card(CallOfTheHaunted, CardLocation.SpellZone, 1), 0);
                duel.CurrentChainInfo.Last().Targets.Add(kristya);
                duel.SolvingChainIndex = 2;
                enemy.Graveyard.Remove(kristya);
                enemy.MonsterZone[1] = Card(Kristya, CardLocation.MonsterZone, 1);
                enemy.MonsterZone[1].Sequence = 1;
                ai.OnChainSolved(2);
            }

            duel.SolvingChainIndex = 1;
            bool draw = state == "main" || state == "battle" || state == "spare partner" || state == "disabled Kristya";
            Check(ai.OnSelectYesNo(Cupsy * 16 + 2) == draw, "recheck the Cooky Way line at Cupsy resolution in " + state);
            if (!draw)
            {
                var surprise = Card(Surprise, CardLocation.Deck);
                var other = Card(Marshmao, CardLocation.Deck);
                var offers = state == "set threat" ? new[] { surprise, other } : new[] { other, surprise };
                Check(Select(HintMsg.AddToHand, 1, 1, offers).Single() == surprise, "search Surprise in " + state);
            }
            Finish();
            Check(!ai.HaveSelectedCards(), "no stale Cupsy search in " + state);
        }
    }

    private static void SimultaneousRemoval()
    {
        const int Acroquey = 93360904;
        foreach (bool alternate in new[] { true, false })
        {
            Start(CookyWay);
            duel.Turn = 2;
            duel.Player = 1;
            var field = bot.SpellZone[5] = Card(Acroquey, CardLocation.SpellZone);
            var threat = duel.Fields[1].MonsterZone[0] = Card(20001443, CardLocation.MonsterZone, 1);
            var target = alternate ? Card(Mignon, CardLocation.SpellZone, 1) : threat;
            if (alternate)
                duel.Fields[1].SpellZone[5] = target;
            Chain(bot.MonsterZone[0], 0);
            duel.ChainTargets.Add(threat);
            duel.CurrentChainInfo.Last().Targets.Add(threat);
            Chain(field, 0);
            var offered = alternate ? new[] { threat, target } : new[] { threat };
            Check(Select(HintMsg.Destroy, 1, 1, offered).Single() == target,
                "Acroquey chooses a separate target if Cooky Way will flip the monster");
            Finish();
        }
    }

    private static void BounceAfterCookyWay()
    {
        const int Martyr = 59138498, FallenParadise = 65861210;
        Start(CookyWay, Marshmao, Snatchy);
        duel.Turn = 2;
        ai.OnNewTurn();
        var enemy = duel.Fields[1];
        var first = enemy.MonsterZone[0] = Card(Martyr, CardLocation.MonsterZone, 1);
        var second = enemy.MonsterZone[2] = Card(Martyr, CardLocation.MonsterZone, 1);
        var third = enemy.MonsterZone[3] = Card(Martyr, CardLocation.MonsterZone, 1);
        first.Position = third.Position = (int)CardPosition.FaceUpDefence;
        second.Sequence = 2;
        third.Sequence = 3;
        Chain(bot.MonsterZone[0], 0);
        Finish();
        // Only the two face-down positions remain visible after the flip.
        var left = enemy.MonsterZone[1] = new ClientCard(0, CardLocation.MonsterZone, 1,
            (int)CardPosition.FaceDownDefence) { Controller = 1 };
        var right = enemy.MonsterZone[4] = new ClientCard(0, CardLocation.MonsterZone, 4,
            (int)CardPosition.FaceDownDefence) { Controller = 1 };
        var back = enemy.SpellZone[5] = Card(FallenParadise, CardLocation.SpellZone, 1);
        back.Sequence = 5;
        Chain(bot.SpellZone[0] = Card(Surprise, CardLocation.SpellZone), 0);
        duel.SolvingChainIndex = 1;
        var chosen = Select(HintMsg.ReturnToHand, 2, 2, first, left, second, third, right, back);
        Check(chosen.Contains(left) && chosen.Contains(right),
            "return the flipped monsters before the three face-up zero-attack Martyrs");
        Finish();
    }

    private static void ObservedStats(ClientCard card, int attack, int defense)
    {
        using (var stream = new MemoryStream())
        {
            var writer = new BinaryWriter(stream);
            writer.Write((int)(Query.Attack | Query.Defence));
            writer.Write(attack);
            writer.Write(defense);
            stream.Position = 0;
            card.Update(new BinaryReader(stream), duel);
        }
    }

    private static void BattleBeforeLittleKnight()
    {
        const int Aluber = 62962630, Kitt = 45484331, Quem = 45883110, LusterDragon = 11091375;
        const int MysticalElf = 15025844, BookOfMoon = 14087893;
        foreach (string state in new[] { "01", "lethal", "Kitt", "Normal", "unknown", "printed DEF", "live DEF",
            "other effect", "Book", "negated", "moved", "reset", "backrow", "second monster", "no battle",
            "Main2", "no boost", "defense", "Surprise", "S:P lock" })
        {
            Start(CookyWay);
            duel.Turn = 2;
            ai.OnNewTurn();
            ai.OnNewPhase();
            DrawHand(Mignon, Surprise, Marshmao);
            var enemy = duel.Fields[1];
            var way = bot.MonsterZone[0];
            bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == CookyWay));
            if (state != "no boost")
                bot.SpellZone[5] = Card(Mignon, CardLocation.SpellZone);
            if (state == "lethal")
                enemy.LifePoints = 2600;
            if (state == "S:P lock")
            {
                Chain(Card(LittleKnight, CardLocation.MonsterZone), 0);
                Finish();
            }
            int face = (int)CardPosition.FaceUpAttack, hidden = (int)CardPosition.FaceDownDefence;
            var defender = enemy.MonsterZone[0] = new ClientCard(0, CardLocation.MonsterZone, 0, hidden) { Controller = 1 };
            if (state != "unknown")
            {
                int id = state == "Kitt" ? Kitt : state == "Normal" ? LusterDragon : state == "printed DEF" ? MysticalElf
                    : state == "other effect" ? Quem : Aluber;
                defender = enemy.MonsterZone[0] = Card(id, CardLocation.MonsterZone, 1);
                ObservedStats(defender, id == Aluber ? 800 : defender.Attack,
                    state == "printed DEF" ? 1500 : state == "live DEF" ? 1800 : defender.Data.Defense);
                Chain(way, 0);
                duel.CurrentChainInfo.Last().Targets.Add(defender);
                bool book = state == "Book" || state == "negated";
                if (book)
                {
                    ChainWithDescription(Card(BookOfMoon, CardLocation.SpellZone, 1), 0);
                    duel.CurrentChainInfo.Last().Targets.Add(defender);
                }
                duel.SolvingChainIndex = book ? 2 : 1;
                defender.Position = hidden;
                ai.OnPosChange(defender, face, hidden);
                // Only the face-up observation may inform the attack order.
                defender.SetId(0);
                ObservedStats(defender, 0, 0);
                if (book)
                    ai.OnChainSolved(2);
                Finish(state == "negated");
                if (state == "moved")
                {
                    ai.OnMove(defender, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Hand);
                    enemy.MonsterZone[0] = new ClientCard(0, CardLocation.MonsterZone, 0, hidden) { Controller = 1 };
                }
            }
            if (state == "backrow")
                enemy.SpellZone[1] = new ClientCard(0, CardLocation.SpellZone, 1, hidden) { Controller = 1 };
            if (state == "second monster")
                enemy.MonsterZone[1] = Card(Aluber, CardLocation.MonsterZone, 1);
            if (state == "Surprise")
            {
                Chain(Card(Surprise, CardLocation.SpellZone), 0);
                duel.SolvingChainIndex = 1;
            }
            bot.Hand.Remove(bot.Hand.Single(c => c.Id == Marshmao));
            var mao = Card(Marshmao, CardLocation.MonsterZone);
            duel.AddCard(CardLocation.MonsterZone, mao, 0, 1, face, Marshmao);
            ai.OnMove(mao, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
            if (state == "Surprise")
                Finish();
            if (state == "defense")
                mao.Position = (int)CardPosition.FaceUpDefence;
            if (state != "no boost")
            {
                ObservedStats(way, 2600, 0);
                ObservedStats(mao, 1800, 600);
            }
            if (state == "reset")
            {
                duel.Turn += 2;
                ai.OnNewTurn();
                ai.OnNewPhase();
            }
            if (state == "Main2")
            {
                duel.Phase = DuelPhase.Main2;
                ai.OnNewPhase();
            }
            var main = Idle(state != "no battle" && state != "Main2");
            main.SpecialSummonableCards.Add(bot.ExtraDeck.Single(c => c.Id == LittleKnight));
            var decision = ai.OnSelectIdleCmd(main);
            if (state != "01" && state != "Kitt" && state != "Normal" && state != "lethal")
            {
                Check(decision.Action == MainPhaseAction.MainAction.SpSummon, "keep S:P available in " + state);
                continue;
            }
            Check(decision.Action == MainPhaseAction.MainAction.ToBattlePhase && !ai.HaveSelectedCards(),
                "battle before spending two attackers on S:P in " + state);
            duel.Phase = DuelPhase.BattleStep;
            ai.OnNewPhase();
            var battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true };
            foreach (var attacker in state == "Kitt" ? new[] { mao, way } : new[] { way, mao })
            {
                attacker.ActionIndex[1] = battle.AttackableCards.Count;
                battle.AttackableCards.Add(attacker);
            }
            var first = ai.OnSelectBattleCmd(battle);
            Check(first.Action == BattlePhaseAction.BattleAction.Attack && battle.AttackableCards[first.Index] == mao
                && Select(HintMsg.AttackTarget, 1, 1, defender).Single() == defender, "Marshmao clears the known defender");
            mao.Attacked = true;
            enemy.MonsterZone[0] = null;
            ai.OnMove(defender, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
            battle.AttackableCards.Remove(mao);
            way.ActionIndex[1] = 0;
            way.CanDirectAttack = true;
            var direct = ai.OnSelectBattleCmd(battle);
            Check(direct.Action == BattlePhaseAction.BattleAction.Attack && direct.Index == 0 && ai.OnSelectBattleDirectAttack(),
                "retain the 2600 ATK direct attack in " + state);
        }
    }

    private static void SpareMignonDiscard()
    {
        const int Fuwalos = 42141493, Necrovalley = 47355498, MacroCosmos = 30241314, Nibiru = 27204311;
        foreach (bool planned in new[] { true, false })
        {
            foreach (string state in new[] { "Fuwalos first", "Mignon first", "duplicate", "absent offer", "one Snatchy",
                "no field copy", "unused revival", "spent recycling", "Necrovalley", "Macro Cosmos", "Herald" })
            {
                string path = state + (planned ? " planned" : " fallback");
                Start(Snatchy, Cupsy);
                duel.Turn = 4;
                ai.OnNewTurn();
                ai.OnNewPhase();
                if (!planned)
                    ((System.Threading.CancellationTokenSource)PlannerField("_lifetime")).Cancel();
                var enemy = duel.Fields[1];
                enemy.MonsterZone[0] = Card(Nibiru, CardLocation.MonsterZone, 1);
                bool reverse = state == "Mignon first";
                DrawHand(reverse ? Mignon : Fuwalos, reverse ? Fuwalos : Mignon, Surprise, Cupsy, Mignon);
                bot.Hand.RemoveAt(4);
                bot.Hand.RemoveAt(3);
                if (state == "duplicate")
                    bot.Hand.Add(Card(Fuwalos, CardLocation.Hand));
                var spare = bot.Hand.Single(c => c.Id == Mignon);
                var mignon = bot.SpellZone[5] = Card(Mignon, CardLocation.SpellZone);
                mignon.Sequence = 5;
                var snatchy = bot.MonsterZone[5] = bot.MonsterZone[0];
                snatchy.Sequence = 5;
                bot.MonsterZone[0] = null;
                var cupsy = bot.MonsterZone[1];
                bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Snatchy));
                if (state != "one Snatchy")
                {
                    var spent = bot.ExtraDeck.First(c => c.Id == Snatchy);
                    bot.ExtraDeck.Remove(spent);
                    duel.AddCard(CardLocation.Grave, spent, 0, 0, (int)CardPosition.FaceUpAttack, Snatchy);
                }
                if (state == "spent recycling")
                {
                    Chain(Card(Mignon, CardLocation.Grave), 2);
                    Finish(true);
                }
                Chain(Card(Marshmao, CardLocation.Hand), 0);
                Finish(true);
                Chain(Card(Cooky, CardLocation.MonsterZone), 1);
                Finish(true);
                duel.LastSummonPlayer = 0;
                ai.OnSummoning();
                Chain(snatchy, 0);
                Finish();
                if (state != "unused revival")
                {
                    Chain(mignon, 1);
                    Finish();
                }
                Chain(cupsy, 1);
                Finish();
                if (state == "no field copy")
                    bot.SpellZone[5] = null;
                if (state == "Necrovalley")
                    enemy.SpellZone[5] = Card(Necrovalley, CardLocation.SpellZone, 1);
                if (state == "Herald")
                    enemy.MonsterZone[1] = Card(Herald, CardLocation.MonsterZone, 1);
                Check(Special(true, CupsyWay) == CupsyWay && (PlannerField("_pending") != null) == planned,
                    "commit the offered Cupsy Way in " + path);
                var materials = Select(HintMsg.SynchroMaterial, 2, 2, snatchy, cupsy);
                ai.CleanSelectMaterials();
                foreach (var card in materials)
                {
                    bot.MonsterZone[card.Sequence] = null;
                    duel.AddCard(CardLocation.Grave, card, 0, 0, (int)CardPosition.FaceUpAttack, card.Id);
                    ai.OnMove(card, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
                }
                bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == CupsyWay));
                var way = bot.MonsterZone[0] = Card(CupsyWay, CardLocation.MonsterZone);
                ai.OnMove(way, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
                Chain(way, 0);
                if (state == "Macro Cosmos")
                {
                    ChainWithDescription(enemy.SpellZone[0] = Card(MacroCosmos, CardLocation.SpellZone, 1), 0);
                    duel.SolvingChainIndex = 2;
                    ai.OnChainSolved(2);
                }
                duel.SolvingChainIndex = 1;
                var pair = Select(HintMsg.AddToHand, 2, 2, Card(Cupsy, CardLocation.Deck),
                    Card(Cooky, CardLocation.Deck), Card(Marshmao, CardLocation.Deck));
                Check(pair.Any(c => c.Id == Cooky) && pair.Any(c => c.Id == Marshmao), "search before discard in " + path);
                foreach (var card in pair)
                    duel.AddCard(CardLocation.Hand, card, 0, 0, (int)CardPosition.FaceUpAttack, card.Id);
                var offers = bot.Hand.Where(c => state != "absent offer" || c != spare).ToArray();
                var discard = Select(HintMsg.Discard, 1, 1, offers).Single();
                bool recycle = state == "Fuwalos first" || reverse || state == "unused revival" || state == "Herald";
                Check(recycle ? discard == spare : discard.Id == Fuwalos, "break only the live Mignon discard tie in " + path);
                if (!recycle)
                    continue;
                bot.Hand.Remove(discard);
                duel.AddCard(CardLocation.Grave, discard, 0, 0, (int)CardPosition.FaceUpAttack, Mignon);
                Finish();
                Check(bot.Graveyard.Count(c => c.Id == Snatchy) == 2 && bot.HasInExtra(Snatchy),
                    "two spent Snatchy with one remaining in " + path);
                // Later in the line the final Snatchy also becomes Synchro material.
                var last = bot.ExtraDeck.Single(c => c.Id == Snatchy);
                bot.ExtraDeck.Remove(last);
                duel.AddCard(CardLocation.Grave, last, 0, 0, (int)CardPosition.FaceUpAttack, Snatchy);
                var main = Idle();
                main.ActivableCards.Add(discard);
                main.ActivableIndexes.Add(0);
                main.ActivableDescs.Add(Mignon * 16 + 2);
                Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate,
                    "Mignon can still recycle after its field revival in " + path);
                Chain(discard, 2);
                var targets = Select(HintMsg.ToDeck, 2, 2, bot.Graveyard.Where(c => c.IsMonster()).Reverse().ToArray());
                Check(targets.All(c => c.Id == Snatchy), "return two distinct Snatchy with Mignon in " + path);
            }
        }
    }

    private static void KeepFourthSummon()
    {
        const int Imperm = 10045474, Called = 24224830, Veiler = 97268402;
        foreach (string state in new[] { "27", "49", "three", "five", "enemy monster", "empty enemy hand",
            "no Called", "follow-up", "set Surprise", "no Mignon", "disabled", "defense", "100 LP",
            "no Cooky Way", "low damage", "no battle" })
        {
            Start();
            duel.Turn = 2;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var enemy = duel.Fields[1];
            enemy.SpellZone[5] = Card(Mignon, CardLocation.SpellZone, 1);
            if (state != "empty enemy hand")
                for (int i = 0; i < 2; i++)
                    enemy.Hand.Add(new ClientCard(0, CardLocation.Hand, i, 0) { Controller = 1 });
            // Both hands spent three interrupts before drawing the third card.
            DrawHand(Imperm, Imperm, state == "49" ? Imperm : Veiler, Cupsy, Marshmao, Called, Mignon);
            foreach (var card in bot.Hand.Take(3).ToList())
                duel.AddCard(CardLocation.Grave, card, 0, 0, (int)CardPosition.FaceUpAttack, card.Id);
            bot.Hand.Clear();
            if (state == "five")
                ai.OnMove(Card(Token, CardLocation.MonsterZone), 0, 0, 0, (int)CardLocation.MonsterZone);
            var cupsy = bot.MonsterZone[0] = Card(Cupsy, CardLocation.MonsterZone);
            if (state != "three")
                ai.OnMove(cupsy, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            Chain(cupsy, 1);
            Finish(true);
            bot.MonsterZone[0] = null;
            duel.AddCard(CardLocation.Grave, cupsy, 0, 0, (int)CardPosition.FaceUpAttack, Cupsy);
            ai.OnMove(cupsy, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
            var snatchy = bot.MonsterZone[5] = Card(Snatchy, CardLocation.MonsterZone, 0, state == "disabled");
            snatchy.Sequence = 5;
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Snatchy));
            ai.OnMove(snatchy, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
            Chain(snatchy, 0);
            if (state != "no Called")
            {
                var herald = Card(Herald, CardLocation.MonsterZone, 1);
                Chain(herald, 0);
                duel.AddCard(CardLocation.Grave, herald, 1, 0, (int)CardPosition.FaceUpAttack, Herald);
                var called = bot.SpellZone[0] = Card(Called, CardLocation.SpellZone);
                ChainWithDescription(called, 0);
                duel.CurrentChainInfo.Last().Targets.Add(herald);
                duel.SolvingChainIndex = 3;
                enemy.Graveyard.Remove(herald);
                duel.AddCard(CardLocation.Removed, herald, 1, 0, (int)CardPosition.FaceUpAttack, Herald);
                ai.OnMove(herald, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
                ai.OnChainSolved(3);
                duel.SolvingChainIndex = 2;
                duel.NegatedChainIndexList.Add(2);
                ai.OnChainSolved(2);
                bot.SpellZone[0] = null;
                duel.AddCard(CardLocation.Grave, called, 0, 0, (int)CardPosition.FaceUpAttack, Called);
            }
            var mignon = bot.SpellZone[5] = Card(Mignon, CardLocation.SpellZone);
            mignon.Sequence = 5;
            Finish();
            Chain(mignon, 1);
            duel.SolvingChainIndex = 1;
            bot.Graveyard.Remove(cupsy);
            duel.AddCard(CardLocation.MonsterZone, cupsy, 0, 0, (int)CardPosition.FaceUpAttack, Cupsy);
            ai.OnMove(cupsy, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
            Finish();
            Chain(Card(Marshmao, CardLocation.Hand), 0);
            duel.SolvingChainIndex = 1;
            var mao = bot.MonsterZone[1] = Card(Marshmao, CardLocation.MonsterZone);
            mao.Sequence = 1;
            ai.OnMove(mao, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
            Finish();
            if (state == "follow-up")
                bot.Hand.Add(Card(Surprise, CardLocation.Hand));
            if (state == "set Surprise")
                bot.SpellZone[1] = new ClientCard(Surprise, CardLocation.SpellZone, 1, (int)CardPosition.FaceDownDefence);
            if (state == "no Mignon")
                bot.SpellZone[5] = null;
            if (state == "100 LP")
                bot.LifePoints = 100;
            if (state == "defense")
                mao.Position = (int)CardPosition.FaceUpDefence;
            if (state == "enemy monster")
                enemy.MonsterZone[0] = Card(11091375, CardLocation.MonsterZone, 1);
            if (state == "no Cooky Way")
                bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == CookyWay));
            int boost = state == "no Mignon" ? 0 : 1500;
            ObservedStats(snatchy, 600 + boost, 0);
            ObservedStats(cupsy, boost, 1600);
            ObservedStats(mao, 800 + boost, 600);
            if (state == "low damage")
                enemy.LifePoints = 12000;

            bool mirror = state == "27" || state == "49";
            if (mirror)
            {
                var first = Idle(true);
                foreach (int id in new[] { CupsyWay, LollipoWay, CookyWay })
                {
                    var card = bot.ExtraDeck.First(c => c.Id == id);
                    card.ActionIndex[1] = first.SpecialSummonableCards.Count;
                    first.SpecialSummonableCards.Add(card);
                }
                Check(PlannerCounter("_summonCount") == 4 && bot.GetFaceupMonsters().Sum(c => c.Attack) == 5900,
                    "three boosted attackers after four summons in " + state);
                Check(ai.OnSelectIdleCmd(first).Action == MainPhaseAction.MainAction.ToBattlePhase && !ai.HaveSelectedCards(),
                    "attack before a fifth summon in " + state);
                enemy.LifePoints -= 5900;
            }
            duel.Phase = state == "no battle" ? DuelPhase.Main1 : DuelPhase.Main2;
            ai.OnNewPhase();
            var second = Idle();
            second.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == CupsyWay));
            var action = ai.OnSelectIdleCmd(second);
            if (!mirror)
            {
                Check(action.Action == MainPhaseAction.MainAction.SpSummon, "keep the offered Synchro in " + state);
                continue;
            }
            Check(action.Action == MainPhaseAction.MainAction.ToEndPhase && !ai.HaveSelectedCards(),
                "leave Snatchy live after battle in " + state);
            duel.Turn++;
            duel.Player = 1;
            duel.Phase = DuelPhase.Main1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            enemy.MonsterZone[0] = Card(Marshmao, CardLocation.MonsterZone, 1);
            Check(Accept(snatchy, 1), "Quick Synchro against the next opposing starter in " + state);
            Chain(snatchy, 1);
            bot.LifePoints -= 100;
            duel.SolvingChainIndex = 1;
            var ways = bot.ExtraDeck.Where(c => c.IsCode(CupsyWay, CookyWay, LollipoWay)).ToArray();
            Check(Select(HintMsg.SpSummon, 1, 1, ways).Single().Id == CookyWay, "choose Cooky Way in " + state);
            var pair = Select(HintMsg.SynchroMaterial, 2, 2, mao, cupsy, snatchy);
            Check(pair.Contains(snatchy) && pair.Contains(mao), "preserve Cupsy during the Quick Synchro");
        }
    }

    private static void CookyWayBattleRecovery()
    {
        const int Frostosaurus = 6631034, LusterDragon = 11091375, UltimateDragon = 23995346;
        const int Ash = 14558127, Fuwalos = 42141493, Nibiru = 27204311, Called = 24224830, Imperm = 10045474;
        foreach (string state in new[] { "battle", "reversed", "main 2", "one monster", "high DEF" })
        {
            // Turn 11 of the short Cupsy opening. The last Snatchy revived
            // Cupsy through Mignon, and Cupsy found another Surprise.
            Start(Cupsy, Snatchy);
            duel.Turn = 11;
            duel.Phase = state == "main 2" ? DuelPhase.Main2 : DuelPhase.Main1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            bot.LifePoints = 6200;
            duel.Fields[1].LifePoints = 7300;
            // Account for all 15 cards that left the Main Deck, including
            // the seven now on the field or in the graveyard.
            DrawHand(Ash, Ash, Ash, Fuwalos, Fuwalos, Fuwalos, Nibiru, Surprise,
                Cupsy, Cooky, Marshmao, Surprise, Mignon, Called, Imperm);
            while (bot.Hand.Count > 8)
                bot.Hand.RemoveAt(8);
            bot.SpellZone[1] = Card(Called, CardLocation.SpellZone);
            bot.SpellZone[3] = Card(Imperm, CardLocation.SpellZone);
            bot.SpellZone[1].Position = bot.SpellZone[3].Position = (int)CardPosition.FaceDownDefence;
            var mignon = bot.SpellZone[5] = Card(Mignon, CardLocation.SpellZone);
            mignon.Sequence = 5;
            var cupsy = bot.MonsterZone[0];
            var snatchy = bot.MonsterZone[5] = bot.MonsterZone[1];
            snatchy.Sequence = 5;
            bot.MonsterZone[1] = null;
            ObservedStats(snatchy, 1600, 0);
            ObservedStats(cupsy, 1000, 1600);
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Snatchy));
            foreach (int id in new[] { Snatchy, Snatchy, CupsyWay, LollipoWay, Marcher, Herald, Elf, LittleKnight })
                bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == id));
            foreach (int id in new[] { Snatchy, Cooky, Snatchy, Marcher, Elf, Herald, CupsyWay,
                Surprise, LittleKnight, LollipoWay, Marshmao })
                bot.Graveyard.Add(Card(id, CardLocation.Grave));
            ai.OnMove(snatchy, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
            Chain(mignon, 1);
            duel.SolvingChainIndex = 1;
            ai.OnMove(cupsy, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
            Finish();
            Chain(cupsy, 1);
            Finish();
            var enemy = duel.Fields[1];
            var luster = enemy.MonsterZone[1] = Card(LusterDragon, CardLocation.MonsterZone, 1);
            luster.Sequence = 1;
            ObservedStats(luster, 1900, 1600);
            if (state != "one monster")
            {
                bool high = state == "high DEF";
                var other = enemy.MonsterZone[0] = Card(high ? UltimateDragon : Frostosaurus, CardLocation.MonsterZone, 1);
                ObservedStats(other, high ? 4500 : 2600, high ? 3800 : 1700);
            }
            int choice = state == "reversed" ? Special(true, CookyWay, CupsyWay)
                : Special(state != "main 2", CupsyWay, CookyWay);
            bool clearBoth = state == "battle" || state == "reversed";
            Check(choice == (clearBoth ? CookyWay : CupsyWay), "compare two attacks against rebuilding Herald in " + state);
        }
    }

    private static void CookyAttackTarget()
    {
        const int Nibiru = 27204311, PrimalToken = 27204312, DracoBerserker = 5041348;
        foreach (bool canBattle in new[] { false, true })
        {
            Start(Nibiru, Cooky);
            duel.Turn = 2;
            var nibiru = bot.MonsterZone[0];
            nibiru.Position = (int)CardPosition.FaceUpDefence;
            var defender = duel.Fields[1].MonsterZone[0] = Card(PrimalToken, CardLocation.MonsterZone, 1);
            defender.Position = (int)CardPosition.FaceUpDefence;
            ObservedStats(defender, 4000, 3300);
            var attacker = duel.Fields[1].MonsterZone[1] = Card(DracoBerserker, CardLocation.MonsterZone, 1);
            attacker.Sequence = 1;
            var main = Idle(canBattle);
            main.ReposableCards.Add(nibiru);
            ai.OnMove(bot.MonsterZone[1], 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
            Chain(bot.MonsterZone[1], 1);
            var picked = Select(HintMsg.Target, 1, 1, defender, attacker).Single();
            Check(picked == (canBattle ? attacker : defender),
                "prefer an attack-position target when Cooky can break the tie for Nibiru");
            ObservedStats(picked, picked.Attack - 1000, picked.Defense);
            Finish();
            if (canBattle)
            {
                Check(nibiru.Attack > attacker.Attack && defender.Defense > nibiru.Attack,
                    "lowering ATK opens only the attacking monster");
                Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Repos,
                    "turn Nibiru to attack after Cooky weakens Draco Berserker");
            }
        }
    }

    private static void CookySummonSources()
    {
        const int Nibiru = 27204311, DracoBerserker = 5041348, UltimateDragon = 23995346;
        const int ChaosMax = 55410871;
        foreach (string source in new[] { "normal", "hand", "Way", "unknown", "different copy", "left field", "untargetable" })
        {
            Start(Nibiru, Cooky, Snatchy);
            duel.Turn = 2;
            var cooky = bot.MonsterZone[1];
            var small = duel.Fields[1].MonsterZone[0] = Card(DracoBerserker, CardLocation.MonsterZone, 1);
            var large = duel.Fields[1].MonsterZone[1] = Card(source == "untargetable" ? ChaosMax : UltimateDragon,
                CardLocation.MonsterZone, 1);
            large.Sequence = 1;
            Check(bot.MonsterZone[0].Attack == small.Attack && small.Attack == 3000
                && (source == "untargetable" || large.Attack == 4500), "observed Cooky target powers");
            Idle(true);
            if (source == "normal")
            {
                duel.SummoningCards.Add(cooky);
                duel.LastSummonPlayer = 0;
                ai.OnSummoning();
                duel.SummoningCards.Clear();
            }
            if (source == "hand" || source == "different copy" || source == "left field")
            {
                ai.OnMove(cooky, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
                if (source != "hand")
                {
                    cooky.Location = CardLocation.Grave;
                    ai.OnMove(cooky, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
                    if (source == "different copy")
                    {
                        bot.Graveyard.Add(cooky);
                        cooky = bot.MonsterZone[1] = Card(Cooky, CardLocation.MonsterZone);
                        cooky.Sequence = 1;
                    }
                }
            }
            bool revived = source == "Way" || source == "left field" || source == "untargetable";
            if (revived)
            {
                var way = bot.MonsterZone[1] = Card(CupsyWay, CardLocation.MonsterZone);
                way.Sequence = 1;
                Chain(Card(23434538, CardLocation.Grave, 1), 0);
                Chain(way, 1);
                way.Location = CardLocation.Extra;
                bot.MonsterZone[1] = cooky;
                cooky.Location = CardLocation.MonsterZone;
                cooky.IsSpecialSummoned = true;
                duel.SolvingChainIndex = 2;
                ai.OnMove(cooky, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
                ai.OnChainSolved(2);
                Finish();
            }
            Chain(cooky, 1);
            // Chaos MAX cannot be targeted. The actual prompt omits it.
            var offers = source == "untargetable" ? new[] { small } : new[] { large, small };
            var target = Select(HintMsg.Target, 1, 1, offers).Single();
            bool attackOnly = source == "normal" || source == "hand";
            Check(target == (attackOnly || offers.Length == 1 ? small : large),
                "distinguish Cooky's attack reduction from destruction after " + source);
            if (revived)
            {
                duel.SolvingChainIndex = 1;
                Check(ai.OnSelectYesNo(Cooky * 16 + 2), "destroy the vulnerable target after " + source);
            }
            Finish();
        }
    }

    private static void CookySpellSummons()
    {
        const int OneForOne = 2295440, Nibiru = 27204311, DracoBerserker = 5041348, UltimateDragon = 23995346;
        foreach (int id in new[] { Mignon, Surprise, OneForOne })
        {
            foreach (bool fromHand in new[] { false, true })
            {
                if (id == Mignon && fromHand)
                    continue;
                Start(Nibiru, Snatchy);
                duel.Turn = 3;
                ai.OnNewPhase();
                Idle(true);
                var small = duel.Fields[1].MonsterZone[0] = Card(DracoBerserker, CardLocation.MonsterZone, 1);
                var large = duel.Fields[1].MonsterZone[1] = Card(UltimateDragon, CardLocation.MonsterZone, 1);
                large.Sequence = 1;
                int zone = id == Mignon ? 5 : 0;
                var spell = bot.SpellZone[zone] = Card(id, CardLocation.SpellZone);
                spell.Sequence = zone;
                CardLocation from = fromHand ? CardLocation.Hand : id == OneForOne ? CardLocation.Deck : CardLocation.Grave;
                if (id == OneForOne)
                    ChainWithDescription(spell, fromHand ? -1 : 0);
                else
                    Chain(spell, id == Mignon ? 1 : 0);
                if (!fromHand)
                {
                    // The newest link is not the Spell summoning Cooky.
                    Chain(Card(23434538, CardLocation.Grave, 1), 0);
                    duel.SolvingChainIndex = 2;
                    ai.OnChainSolved(2);
                }
                duel.SolvingChainIndex = 1;
                var cooky = bot.MonsterZone[2] = Card(Cooky, CardLocation.MonsterZone);
                cooky.Sequence = 2;
                ai.OnMove(cooky, 0, (int)from, 0, (int)CardLocation.MonsterZone);
                cooky.IsSpecialSummoned = true;
                Finish();

                Chain(cooky, 1);
                var offers = fromHand ? new[] { small, large } : new[] { large, small };
                Check(Select(HintMsg.Target, 1, 1, offers).Single() == small,
                    "Cooky opens a winning Nibiru attack after " + id + " from " + from);
                Finish();
                Check(ai.Executor.OnSelectBattleDirectAttack(cooky, true) == (id != Surprise),
                    "only Surprise prevents Cooky's direct attack");
                ai.OnNewTurn();
                Check(ai.Executor.OnSelectBattleDirectAttack(cooky, true), "Surprise restriction expires for Cooky");
            }
        }
    }

    private static void CookyProtection()
    {
        const int Phantasmal = 7894706, Beelzeus = 8763963, UltimateFalcon = 86221741;
        foreach (int id in new[] { Phantasmal, Beelzeus, UltimateFalcon })
        {
            foreach (bool disabled in new[] { false, true })
            {
                Start(Cooky);
                duel.Turn = 2;
                duel.Player = 1;
                var large = duel.Fields[1].MonsterZone[0] = Card(id, CardLocation.MonsterZone, 1, disabled);
                var other = duel.Fields[1].MonsterZone[1] = Card(27204311, CardLocation.MonsterZone, 1);
                other.Sequence = 1;
                Check(large.Attack > other.Attack, "the protected target has more ATK than Nibiru");
                Chain(bot.MonsterZone[0], 1);
                var target = Select(HintMsg.Target, 1, 1, large, other).Single();
                Check(target == (disabled ? large : other), "Cooky prefers an exposed monster against " + id);
                Finish();

                Start(Cooky);
                ai.OnNewPhase();
                large = duel.Fields[1].MonsterZone[0] = Card(id, CardLocation.MonsterZone, 1, disabled);
                Chain(bot.MonsterZone[0], 1);
                Check(Select(HintMsg.Target, 1, 1, large).Single() == large, "keep a lone legal Cooky offer");
                duel.CurrentChainInfo.Last().Targets.Add(large);
                duel.SolvingChainIndex = 1;
                Check(ai.OnSelectYesNo(Cooky * 16 + 2) == (disabled || id != Beelzeus),
                    "reduce ATK against active destruction immunity, without assuming Phantasmal has charges");
                Finish();
            }
        }
    }

    private static void CookyDestructionChoice()
    {
        const int Beelze = 34408491, RedSupernova = 99585850, Borrelsword = 85289965;
        foreach (int id in new[] { Borrelsword, Beelze, RedSupernova })
        {
            foreach (bool disabled in new[] { true, false })
            {
                foreach (bool reverse in new[] { false, true })
                {
                    Start(Cooky);
                    var enemy = duel.Fields[1];
                    var dragon = enemy.MonsterZone[4] = Card(id, CardLocation.MonsterZone, 1, disabled);
                    var elf = enemy.MonsterZone[5] = Card(Elf, CardLocation.MonsterZone, 1);
                    dragon.Sequence = 4;
                    elf.Sequence = 5;
                    Chain(bot.MonsterZone[0], 1);
                    var offers = reverse ? new[] { elf, dragon } : new[] { dragon, elf };
                    var target = Select(HintMsg.Target, 1, 1, offers).Single();
                    Check(target == (disabled || id == Borrelsword ? dragon : elf),
                        "Cooky distinguishes effect protection from battle protection against " + id);
                    Finish();
                }

                foreach (bool changed in new[] { false, true })
                {
                    Start(Cooky);
                    ai.OnNewPhase();
                    var dragon = duel.Fields[1].MonsterZone[0] = Card(id, CardLocation.MonsterZone, 1, disabled);
                    Chain(bot.MonsterZone[0], 1);
                    var picked = Select(HintMsg.Target, 1, 1, dragon).Single();
                    duel.CurrentChainInfo.Last().Targets.Add(picked);
                    if (changed)
                    {
                        // A higher chain link changed the target's negation status.
                        using (var stream = new MemoryStream())
                        {
                            var writer = new BinaryWriter(stream);
                            writer.Write((int)Query.Status);
                            writer.Write(disabled ? 0 : 1);
                            stream.Position = 0;
                            dragon.Update(new BinaryReader(stream), duel);
                        }
                    }
                    duel.SolvingChainIndex = 1;
                    bool destroy = id == Borrelsword || disabled != changed;
                    Check(ai.OnSelectYesNo(Cooky * 16 + 2) == destroy,
                        "Cooky rechecks effect protection at resolution against " + id);
                    Finish();
                }
            }
        }
    }

    private static void SpentWay()
    {
        foreach (int id in new[] { CupsyWay, CookyWay })
        {
            foreach (string state in new[] { "only trigger", "spent", "negated", "no pair", "unoffered", "new turn" })
            {
                Start(Snatchy, Cupsy, id);
                duel.Turn = 2;
                duel.Player = 1;
                if (id == CookyWay)
                    duel.Fields[1].MonsterZone[0] = Card(27204311, CardLocation.MonsterZone, 1);
                bot.Graveyard.Add(Card(Marshmao, CardLocation.Grave));
                if (state != "no pair")
                    bot.Graveyard.Add(Card(Cooky, CardLocation.Grave));
                var way = bot.MonsterZone[2];
                Chain(way, 0);
                Finish(state == "negated");
                if (state != "only trigger")
                {
                    Chain(Card(23434538, CardLocation.Grave, 1), 0);
                    Chain(way, 1);
                    bot.MonsterZone[2] = null;
                    way.Location = CardLocation.Extra;
                    duel.SolvingChainIndex = 2;
                    ai.OnChainSolved(2);
                    Finish();
                }
                if (state == "new turn")
                {
                    duel.Turn++;
                    duel.Player = 0;
                    ai.OnNewTurn();
                }
                Chain(bot.MonsterZone[0], 1);
                duel.SolvingChainIndex = 1;
                var first = Card(id, CardLocation.Extra);
                var offers = state == "unoffered" ? new[] { first } : new[] { first, Card(LollipoWay, CardLocation.Extra) };
                int pick = Select(HintMsg.SpSummon, 1, 1, offers).Single().Id;
                Check(pick == (state == "spent" || state == "negated" ? LollipoWay : id),
                    "quick Synchro considers both limits and offered replacements for " + id + " " + state);
                Finish();
            }
        }
    }

    private static void SearchBudget()
    {
        Start();
        DrawHand(Cupsy, Drones, 14558127, 97268402, 24224830);
        var main = Idle();
        main.SummonableCards.Add(bot.Hand[0]);
        var slots = (System.Threading.SemaphoreSlim)typeof(YummyExecutor).GetField("SearchSlots",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        int available = slots.CurrentCount;
        int taken = 0;
        try
        {
            while (taken < available && slots.Wait(0))
                taken++;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var choice = ai.OnSelectIdleCmd(main);
            timer.Stop();
            Check(taken > 0 && PlannerCounter("_searchCount") == 0 && timer.ElapsedMilliseconds < 1000,
                "queued search timeout covers slot acquisition");
            Check(choice.Action == MainPhaseAction.MainAction.Summon && !ai.HaveSelectedCards(),
                "a slot timeout falls back to a real offered action");
        }
        finally
        {
            if (taken > 0)
                slots.Release(taken);
        }
        main = Idle();
        main.SummonableCards.Add(bot.Hand[0]);
        ai.OnSelectIdleCmd(main);
        Check(PlannerCounter("_searchCount") == 1 && slots.CurrentCount == available,
            "a new offer gets a fresh search with no leaked permit");
    }

    private static void ConserveUnderDrawTax()
    {
        Start(Snatchy, Cooky);
        Chain(Card(42141493, CardLocation.Hand, 1), 0);
        Finish();
        Check(Special(CupsyWay, LollipoWay) == 0 && PlannerCounter("_alternatives") > 0,
            "preserve a quick Synchro for next turn instead of feeding Fuwalos");
        Check(!ai.HaveSelectedCards(), "stopping does not leave material requests");
        ai.OnNewTurn();
        Check(Special(CupsyWay, LollipoWay) == CupsyWay, "resume when Fuwalos expires");
    }

    private static void PlanAndRecover()
    {
        Start();
        DrawHand(Cupsy, Drones, 14558127, 97268402, 24224830);
        ClientCard cupsy = bot.Hand[0], drones = bot.Hand[1];
        var main = Idle();
        main.SummonableCards.Add(cupsy);
        main.ActivableCards.Add(drones);
        main.ActivableDescs.Add(0);
        main.ActivableIndexes.Add(0);
        int before = PlannerCounter("_searchCount");
        var choice = ai.OnSelectIdleCmd(main);
        Check(choice.Action == MainPhaseAction.MainAction.Activate && choice.Index == 0,
            "Drones before Cupsy keeps the normal summon");
        int searches = PlannerCounter("_searchCount");
        int divergences = PlannerCounter("_divergences");
        Check(searches > before && PlannerCounter("_alternatives") >= 2 && PlannerCounter("_depth") > 1,
            "search compared multiple lines beyond the first action");
        Check(!ai.HaveSelectedCards(), "unchosen normal line did not queue materials");

        // The activation leaves the hand. Its resolution makes no token.
        bot.Hand.Remove(drones);
        bot.SpellZone[0] = Card(Drones, CardLocation.SpellZone);
        Chain(bot.SpellZone[0], 0);
        Finish(true);
        bot.SpellZone[0] = null;
        bot.Graveyard.Add(Card(Drones, CardLocation.Grave));
        main = Idle();
        main.SummonableCards.Add(cupsy);
        choice = ai.OnSelectIdleCmd(main);
        Check(choice.Action == MainPhaseAction.MainAction.Summon && choice.Index == 0,
            "after Drones is negated, take the remaining normal summon");
        Check(PlannerCounter("_searchCount") > searches && PlannerCounter("_divergences") > divergences,
            "missing token caused a new search");
        Check(!ai.HaveSelectedCards() && bot.Graveyard.Single().Id == Drones && bot.GetMonsterCount() == 0,
            "replanning keeps predicted summons out of observed state");

        Start();
        DrawHand(27204311, 14558127, 97268402, 24224830, 10045474);
        Check(ai.OnSelectIdleCmd(Idle()).Action == MainPhaseAction.MainAction.ToEndPhase
            && !ai.HaveSelectedCards(), "do not invent an unavailable starter");
    }

    public static int Main(string[] args)
    {
        try
        {
            NamedCardsManager.Init(args[0]);
            Search();
            Routes();
            SorrowcatRecovery();
            SorrowcatEntry();
            SorrowcatFreesExtraZone();
            Interruptions();
            Recovery();
            DronesAfterKagari();
            ArenaDecisions();
            ContinueWithCupsy();
            DynamicElfMaterials();
            PostChainLink();
            SpentLinkMaterial();
            DirectAttackLocks();
            PlanAndRecover();
            ExpireAfterCommit();
            EtudeMaterials();
            CompetingLocks();
            OpponentTurnSearch();
            QuickSynchroWindow();
            CupsyAtResolution();
            CupsyDrawUnderSearchLock();
            SimultaneousRemoval();
            BounceAfterCookyWay();
            CookyWayBattleRecovery();
            BattleBeforeLittleKnight();
            SpareMignonDiscard();
            KeepFourthSummon();
            CookyAttackTarget();
            CookySummonSources();
            CookySpellSummons();
            CookyProtection();
            CookyDestructionChoice();
            SpentWay();
            RescueAshOnCupsy();
            SecondVeilerBeforeCalled();
            NibiruAfterDisable();
            SurpriseBeforeHerald();
            CupsyWayReturnWindow();
            OtherWayReturnWindows();
            AssistBeforeMignon();
            SaveAshForBrandedFusion();
            CalledAfterHandCost();
            CalledOnPaidHerald();
            CalledOnFusionChain();
            CalledFusionGuards();
            ImpermBeforeHerald();
            SpareMignonBeforeHerald();
            HeraldAfterCalled();
            ClearVisibleLock();
            SearchBudget();
            ConserveUnderDrawTax();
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
