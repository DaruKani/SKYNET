// These are synthetic decisions and prompt checks. They do not execute Lua.
// In a VS Developer PowerShell from the repository root, with an isolated WindBot build in $bin:
// $db = (Resolve-Path DeckWorkshop/Data/standard/cards.cdb).Path
// csc /nologo /langversion:6 /platform:x64 "/r:$bin/WindBot.exe" "/out:$bin/WhiteForestChecks.exe" WindBot/Tools/Executors/WhiteForest/WhiteForestChecks.cs
// Push-Location $bin
// try { & .\WhiteForestChecks.exe $db } finally { Pop-Location }
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using static WindBot.Game.AI.Decks.WhiteForestExecutor.CardId;

internal static class WhiteForestChecks
{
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
            writer.Write((int)(Query.Type | Query.Level | Query.Attribute | Query.Race | Query.Attack | Query.Defence | Query.Status | Query.Link));
            writer.Write(data.Type);
            writer.Write(data.HasType(CardType.Link) ? 0 : data.Level);
            writer.Write(data.Attribute);
            writer.Write(data.Race);
            writer.Write(data.Attack);
            writer.Write(data.Defense);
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
        var deck = File.ReadAllLines("Decks/AI_WhiteForest.ydk");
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
        ai.Executor = new WhiteForestExecutor(ai, duel);
        ai.OnNewTurn();
        ai.OnNewPhase();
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

    private static MainPhase Idle(bool battle = false)
    {
        return duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = battle };
    }

    private static int PlannerCounter(string name)
    {
        var field = typeof(WhiteForestExecutor).GetField(name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (field == null || field.FieldType != typeof(int))
            throw new InvalidOperationException("Missing planner diagnostic " + name);
        return (int)field.GetValue(ai.Executor);
    }

    private static void DrawHand(params int[] ids)
    {
        var remaining = File.ReadAllLines("Decks/AI_WhiteForest.ydk").SkipWhile(s => s != "#main")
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

    private static void OfferActivation(MainPhase main, ClientCard card, int description)
    {
        main.ActivableIndexes.Add(main.ActivableCards.Count);
        main.ActivableCards.Add(card);
        main.ActivableDescs.Add(description);
    }

    private static void OfferNormal(MainPhase main, ClientCard card)
    {
        card.ActionIndex[0] = main.SummonableCards.Count;
        main.SummonableCards.Add(card);
    }

    private static void PayThenRecover()
    {
        Start(Astellar);
        DrawHand(InfiniteImpermanence, Tales, Elzette, MaxxC, AshBlossomJoyousSpring);
        var astellar = bot.MonsterZone[0];
        var tales = bot.Hand[1];
        var spare = bot.Hand[0];
        Chain(astellar, 0);
        Check(Select(HintMsg.ToGrave, 1, 1, spare, tales).Single() == tales,
            "pay a resettable Tales before Impermanence");
        bot.Hand.Remove(tales);
        var grave = Card(Tales, CardLocation.Grave);
        bot.Graveyard.Add(grave);
        Finish(true);
        Check(!ai.HaveSelectedCards() && bot.Graveyard.Single() == grave && bot.Hand.Contains(spare),
            "negation keeps the paid cost and leaves other cards alone");
        Check(Accept(grave, 1), "reset Tales even after Astellar was negated");
        Chain(grave, 1);
        Finish();
        bot.Graveyard.Remove(grave);
        var reset = bot.SpellZone[0] = Card(Tales, CardLocation.SpellZone);
        var main = Idle();
        OfferActivation(main, reset, 0);
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate,
            "Tales reset and search are distinct effects");
        Chain(reset, 0);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Rucia, CardLocation.Deck),
            Card(AzaminaElzette, CardLocation.Deck)).Single().Id == Rucia, "find a tuner for stranded Astellar");
    }

    private static void PromptOwnership()
    {
        Start(Silvy);
        Chain(bot.MonsterZone[0], 0);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Woes, CardLocation.Deck),
            Card(Witch, CardLocation.Deck)).Single().Id == Witch, "Silvy opens Witch");
        Finish();
        Chain(bot.SpellZone[5] = Card(Witch, CardLocation.SpellZone), 0);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Astellar, CardLocation.Deck),
            Card(AzaminaElzette, CardLocation.Deck)).Single().Id == AzaminaElzette,
            "Witch finds the level two extender for Silvy");
        Finish();

        Start(Rciela);
        bot.Graveyard.Add(Card(AzaminaElzette, CardLocation.Grave));
        Chain(bot.MonsterZone[0], 0);
        Chain(bot.Graveyard[0], 1);
        duel.SolvingChainIndex = 2;
        var morrian = Card(Morrian, CardLocation.Deck);
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Spoils, CardLocation.Deck), morrian).Single() == morrian,
            "Azamina Elzette finds Morrian on link two");
        bot.Hand.Add(Card(Morrian, CardLocation.Hand));
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Tales, CardLocation.Deck),
            Card(Elzette, CardLocation.Deck)).Single().Id == Elzette,
            "resolve Rciela using link one and the observed Morrian");
        Finish();

        Start(Diabell);
        var tales = Card(Tales, CardLocation.Grave);
        var witch = Card(Witch, CardLocation.Grave);
        bot.Graveyard.Add(tales);
        bot.Graveyard.Add(witch);
        Chain(bot.MonsterZone[0], 0);
        Check(Select(HintMsg.AddToHand, 1, 1, witch, tales).Single() == tales, "Queen targets on activation");
        Finish();
        Chain(Card(Diabellze, CardLocation.MonsterZone), 1);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.ToGrave, 1, 1, Card(Vengeance, CardLocation.Deck),
            Card(Curse, CardLocation.Deck)).Single().Id == Curse, "Diabellze sends Curse before Filia");
        Finish();
        Chain(Card(Filia, CardLocation.SpellZone), 0);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.OperateCard, 1, 1, Card(Diabellze, CardLocation.Deck),
            Card(Vengeance, CardLocation.Deck)).Single().Id == Vengeance, "Filia finds Vengeance");
        Finish();
        Chain(Card(Vengeance, CardLocation.Hand), 0);
        var filia = Card(Filia, CardLocation.Grave);
        Check(Select(HintMsg.Remove, 1, 1, tales, filia).Single() == filia, "first cost is spent Filia");
        var curse = Card(Curse, CardLocation.Grave);
        Check(Select(0, 1, 1, curse).Single() == curse, "second cost is a separate no-hint trap prompt");
        Finish(true);
        Check(!ai.HaveSelectedCards(), "no stale Vengeance selections");
    }

    private static void MaterialsAndInteraction()
    {
        Start(Astellar, Silvy);
        bot.Hand.Add(Card(Tales, CardLocation.Hand));
        Check(Special(TriEdge, Rciela) == Rciela, "live search beats blind draw");
        Check(Select(HintMsg.SynchroMaterial, 1, 1, bot.MonsterZone[1]).Single().Id == Silvy,
            "use an offered tuner");
        Start(Astellar, Silvy);
        Check(Special(Rciela, TriEdge) == TriEdge, "take a draw when no spell or trap can pay for search");
        Start(Rciela, Elzette);
        Check(Special(Diabell) == Diabell, "level six tuner and level two non-tuner");
        Start(TriEdge, Rucia);
        Check(Special(Baronne) == Baronne, "Tri-Edge and level four tuner");
        Start(Astellar, Silvy);
        duel.Fields[1].MonsterZone[0] = Card(71564252, CardLocation.MonsterZone, 1);
        Check(Special(Rciela, Silvera, TriEdge) == Silvera, "flip a face-up Rai-Oh before searching");
        Start(Diabell);
        duel.Player = 1;
        var enemy = duel.Fields[1].MonsterZone[0] = Card(Astellar, CardLocation.MonsterZone, 1);
        Chain(enemy, 0);
        Check(!Accept(bot.MonsterZone[0], 1), "cannot answer without a spell or trap to send");
        bot.Hand.Add(Card(Woes, CardLocation.Hand));
        Check(Accept(bot.MonsterZone[0], 1), "Queen responds after an actual cost becomes available");
        Chain(bot.MonsterZone[0], 1);
        duel.SolvingChainIndex = 2;
        Check(Select(HintMsg.SpSummon, 1, 1, Card(Rciela, CardLocation.Extra),
            Card(Silvera, CardLocation.Extra)).Single().Id == Silvera, "Silvera against a flippable target");

        Start(Vengeance);
        duel.Player = 1;
        var typhoon = duel.Fields[1].SpellZone[0] = Card(5318639, CardLocation.SpellZone, 1);
        Chain(typhoon, 0);
        Check(!Accept(bot.MonsterZone[0], 1), "save half LP against an expiring spell");
        duel.Fields[1].MonsterZone[0] = Card(69247929, CardLocation.MonsterZone, 1);
        Check(Accept(bot.MonsterZone[0], 1), "Vengeance sees a lasting target");
    }

    private static void FreshSilvera()
    {
        foreach (string scenario in new[] { "live", "reverse", "fallback", "no flip", "Skill Drain" })
        {
            Start(Astellar, Silvy);
            DrawHand(Astellar, Silvy);
            bot.Hand.Clear();
            duel.Turn = 3;
            ai.OnNewTurn();
            ai.OnNewPhase();
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Silvera));
            var previous = WoesSummon(Silvera, 2, CardLocation.Extra);
            var prior = duel.Fields[1].MonsterZone[0] = Card(46986414, CardLocation.MonsterZone, 1);
            Chain(previous, 0);
            prior.Position = (int)CardPosition.FaceDownDefence;
            Finish();

            // The first flip has resolved. A fresh wave is distinct from the
            // existing face-down monster or a Link that cannot be turned set.
            var enemy = duel.Fields[1].MonsterZone;
            enemy[1] = Card(41999284, CardLocation.MonsterZone, 1);
            if (scenario != "no flip")
            {
                enemy[2] = Card(89631139, CardLocation.MonsterZone, 1);
                enemy[3] = Card(89631139, CardLocation.MonsterZone, 1);
            }
            if (scenario == "Skill Drain")
                duel.Fields[1].SpellZone[0] = Card(82732705, CardLocation.SpellZone, 1);
            if (scenario == "fallback")
                bot.DeckTrackingActive = false;
            var choice = scenario == "reverse" ? Special(Silvera, Rciela, TriEdge) : Special(TriEdge, Rciela, Silvera);
            bool live = scenario != "no flip" && scenario != "Skill Drain";
            Check((choice == Silvera) == live, "summon another Silvera only for a fresh board, " + scenario);
            if (!live)
                continue;
            var tuner = bot.MonsterZone[1];
            Check(Select(HintMsg.SynchroMaterial, 1, 1, tuner).Single() == tuner,
                "spend the level-four tuner and preserve the first Silvera");
            WoesToGrave(tuner);
            WoesToGrave(bot.MonsterZone[0]);
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Silvera));
            var fresh = WoesSummon(Silvera, 0, CardLocation.Extra);
            Check(Accept(fresh, 0) && bot.MonsterZone[2] == previous, "activate the new copy's flip on the same turn");
        }
    }

    private static void SilveraAgainstImmunity()
    {
        const int ChaosMax = 55410871;
        foreach (bool fallback in new[] { false, true })
        foreach (int id in new[] { 86221741, 71222868, 54082269, 87182127, 76815942, 58604027, ChaosMax })
        foreach (bool other in new[] { false, true })
        {
            Start(Elzette, Rucia);
            DrawHand(Elzette, Rucia);
            bot.Hand.Clear();
            duel.Turn = 5;
            ai.OnNewTurn();
            ai.OnNewPhase();
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Silvera));
            var previous = WoesSummon(Silvera, 4, CardLocation.Extra);
            var enemy = duel.Fields[1].MonsterZone;
            enemy[0] = Card(69247929, CardLocation.MonsterZone, 1);
            Chain(previous, 0);
            enemy[0].Position = (int)CardPosition.FaceDownDefence;
            Finish();
            enemy[1] = Card(id, CardLocation.MonsterZone, 1);
            enemy[1].Sequence = 1;
            if (other)
            {
                enemy[2] = Card(89631139, CardLocation.MonsterZone, 1);
                enemy[2].Sequence = 2;
            }
            if (fallback)
                bot.DeckTrackingActive = false;
            var choice = other ? Special(Rciela, TriEdge, Silvera) : Special(Silvera, TriEdge, Rciela);
            Check(choice == (other || id == ChaosMax ? Silvera : TriEdge),
                "distinguish immunity from targeting protection for " + id + ", mixed " + other + ", fallback " + fallback);
        }
    }

    private static void LocksAndTurnReset()
    {
        Start();
        Chain(Card(94145021, CardLocation.Grave, 1), 0);
        Finish();
        Check(!ai.OnSelectYesNo(Witch * 16 + 3), "do not offer to search under Droll");
        ai.OnNewTurn();
        Check(ai.OnSelectYesNo(Witch * 16 + 3), "turn reset releases Droll");
        Chain(Card(94145021, CardLocation.Grave, 1), 0);
        Finish(true);
        Check(ai.OnSelectYesNo(Witch * 16 + 3), "negated Droll leaves the search available");

        Start(Diabell, Elzette);
        var witch = bot.SpellZone[5] = Card(Witch, CardLocation.SpellZone);
        bot.Hand.Add(Card(Diabellze, CardLocation.Hand));
        var main = Idle();
        OfferActivation(main, witch, Witch * 16 + 2);
        var action = ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
            "offer Witch tuner effect with Queen and level two");
        Chain(witch, 2);
        Check(Select(HintMsg.Target, 1, 1, bot.MonsterZone[0], bot.MonsterZone[1]).Single().Id == Elzette,
            "turn Elzette into Baronne material");
        Finish();
        ClientCard elzette = bot.MonsterZone[1];
        using (var stream = new MemoryStream())
        {
            var writer = new BinaryWriter(stream);
            writer.Write((int)Query.Type);
            writer.Write(elzette.Data.Type | (int)CardType.Tuner);
            stream.Position = 0;
            elzette.Update(new BinaryReader(stream), duel);
        }
        bot.Hand.Add(Card(Tales, CardLocation.Hand));
        var offers = Idle();
        var boss = bot.ExtraDeck.First(c => c.Id == Baronne);
        boss.ActionIndex[1] = 0;
        offers.SpecialSummonableCards.Add(boss);
        OfferActivation(offers, bot.Hand.Single(c => c.Id == Diabellze), Diabellze * 16);
        var climb = ai.OnSelectIdleCmd(offers);
        Check(elzette.IsTuner() && climb.Action == MainPhaseAction.MainAction.SpSummon && climb.Index == 0,
            "use the converted tuner and Queen for Baronne before committing Diabellze");
        var pair = Select(HintMsg.SynchroMaterial, 2, 2, bot.GetMonsters().ToArray());
        Check(pair.Contains(elzette) && pair.Contains(bot.MonsterZone[0]), "use actual tuner and non-tuner objects");

        Start(Baronne);
        var baronne = bot.MonsterZone[0];
        bot.Graveyard.Add(Card(Vengeance, CardLocation.Grave));
        duel.Phase = DuelPhase.Standby;
        Check(!Accept(baronne, 2), "hold unused Baronne on standby");
        duel.Phase = DuelPhase.Main1;
        duel.Player = 1;
        Chain(Card(Astellar, CardLocation.MonsterZone, 1), 0);
        Check(Accept(baronne, 1), "Baronne can answer opponent activation");
        Chain(baronne, 1);
        duel.SolvingChainIndex = 2;
        ai.OnChainSolved(2);
        Finish();
        duel.Phase = DuelPhase.Standby;
        duel.Turn = 3;
        ai.OnNewTurn();
        Check(Accept(baronne, 2), "spent Baronne can trade for Vengeance across turns");
        ai.OnMove(baronne, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Extra);
        Check(!Accept(baronne, 2), "leaving the field retires Baronne use");
    }

    private static bool Flag(string name)
    {
        return (bool)typeof(WhiteForestExecutor).GetField(name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ai.Executor);
    }

    private static void WitchLimits()
    {
        Start();
        var witch = bot.SpellZone[5] = Card(Witch, CardLocation.SpellZone);
        Chain(witch, 0);
        Finish(true);
        Check(!Flag("_darkLock"), "a negated field search imposes no DARK lock");

        Start();
        Chain(bot.SpellZone[5] = Card(Witch, CardLocation.SpellZone), 0);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectYesNo(Witch * 16 + 3), "take Witch search with available targets");
        Check(!Flag("_darkLock"), "selecting yes alone does not impose a lock");
        var added = Card(Astellar, CardLocation.Hand);
        bot.Hand.Add(added);
        ai.OnMove(added, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        Finish();
        Check(Flag("_darkLock"), "Witch added a monster");
        ai.OnNewTurn();
        Check(!Flag("_darkLock"), "DARK lock expires at turn change");
    }

    private static void BattleDamage()
    {
        foreach (bool disabled in new[] { false, true })
        {
            Start(Silvera, Baronne, Rciela);
            bot.MonsterZone[0] = Card(Silvera, CardLocation.MonsterZone, 0, disabled);
            duel.Turn = 3;
            duel.Phase = DuelPhase.BattleStep;
            var battle = duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true };
            ClientCard baronne = bot.MonsterZone[1], rciela = bot.MonsterZone[2];
            var defender = duel.Fields[1].MonsterZone[0] = Card(1184620, CardLocation.MonsterZone, 1);
            defender.Position = (int)CardPosition.FaceUpDefence;
            duel.Fields[1].LifePoints = 2500;
            using (var stream = new MemoryStream())
            {
                var writer = new BinaryWriter(stream);
                writer.Write((int)Query.Attack);
                writer.Write(disabled ? 2000 : 2500);
                stream.Position = 0;
                rciela.Update(new BinaryReader(stream), duel);
            }
            Check(defender.Defense == 1200 && rciela.Attack == (disabled ? 2000 : 2500), "observed battle values");
            battle.AttackableCards.Add(baronne);
            battle.AttackableCards.Add(rciela);
            baronne.ActionIndex[1] = 0;
            rciela.ActionIndex[1] = 1;
            var planned = ai.Executor.OnSelectAttacker(battle.AttackableCards, new[] { defender });
            if (disabled)
            {
                Check(planned == null, "disabled Silvera grants no double piercing");
                continue;
            }
            Check(planned == rciela, "choose lethal double piercing");
            var unknown = Card(0, CardLocation.MonsterZone, 1);
            unknown.Position = (int)CardPosition.FaceDownDefence;
            Check(ai.Executor.OnSelectAttacker(battle.AttackableCards, new[] { unknown }) == null,
                "do not infer damage from concealed defense");
            var accepted = ai.OnSelectBattleCmd(battle);
            Check(accepted.Action == BattlePhaseAction.BattleAction.Attack && accepted.Index == 1,
                "Rciela deals 2600 through 1200 defense before a larger non-piercing attacker");
            Check(Select(HintMsg.AttackTarget, 1, 1, defender).Single() == defender,
                "target the offered face-up defender");
        }
    }

    private static void MorrianCost()
    {
        foreach (var source in new[] { CardLocation.Hand, CardLocation.Grave })
        {
            Start(Diabell);
            var trap = bot.SpellZone[0] = Card(Morrian, CardLocation.SpellZone);
            trap.Position = (int)CardPosition.FaceDownDefence;
            ai.OnMove(trap, 0, (int)source, 0, (int)CardLocation.SpellZone);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            var enemy = duel.Fields[1].MonsterZone[0] = Card(Astellar, CardLocation.MonsterZone, 1);
            Chain(enemy, 0);
            Check(Accept(bot.MonsterZone[0], 1) == (source == CardLocation.Hand),
                "Queen cannot send a Morrian reset from the graveyard to pay her cost");
        }
    }

    private static void Target(ClientCard card)
    {
        duel.CurrentChainInfo.Last().Targets.Add(card);
        duel.ChainTargets.Add(card);
        duel.LastChainTargets.Add(card);
    }

    private static void ConserveReplies()
    {
        foreach (bool second in new[] { false, true })
        {
            Start(Diabell, Vengeance);
            bot.Graveyard.Add(Card(Elzette, CardLocation.Grave));
            var woes = bot.SpellZone[0] = Card(Woes, CardLocation.SpellZone);
            woes.Position = (int)CardPosition.FaceDownDefence;
            duel.Player = 1;
            var search = duel.Fields[1].MonsterZone[0] = Card(Astellar, CardLocation.MonsterZone, 1);
            if (second)
                duel.Fields[1].MonsterZone[1] = Card(Silvy, CardLocation.MonsterZone, 1);
            Chain(search, 0);
            Chain(Card(AshBlossomJoyousSpring, CardLocation.Grave), 0);
            Check(Accept(woes, 0) == second, "save Woes after Ash unless a second live material is present");
            Check(Accept(bot.MonsterZone[1], 1) == second, "save Vengeance after Ash unless another target is present");
        }

        foreach (bool negated in new[] { true, false })
        {
            Start(Diabell, Vengeance);
            bot.Graveyard.Add(Card(Elzette, CardLocation.Grave));
            var woes = bot.SpellZone[0] = Card(Woes, CardLocation.SpellZone);
            woes.Position = (int)CardPosition.FaceDownDefence;
            duel.Player = 1;
            var search = duel.Fields[1].MonsterZone[0] = Card(Astellar, CardLocation.MonsterZone, 1);
            Chain(search, 0);
            Chain(Card(AshBlossomJoyousSpring, CardLocation.Grave), 0);
            duel.SolvingChainIndex = 2;
            if (negated)
                duel.NegatedChainIndexList.Add(2);
            ai.OnChainSolved(2);
            Finish();
            Check(Accept(woes, 0) == negated, "only conserve Woes after a successful Ash");
            Check(Accept(bot.MonsterZone[1], 1) == negated, "only conserve Vengeance after a successful Ash");
            if (!negated)
            {
                Chain(duel.Fields[1].SpellZone[0] = Card(Witch, CardLocation.SpellZone, 1), 0);
                Check(Accept(bot.MonsterZone[1], 1), "respond to a new opposing activation after Ash");
            }
        }

        Start(Diabell, Vengeance);
        bot.Graveyard.Add(Card(Elzette, CardLocation.Grave));
        var trap = bot.SpellZone[0] = Card(Woes, CardLocation.SpellZone);
        trap.Position = (int)CardPosition.FaceDownDefence;
        duel.Player = 1;
        var enemy = duel.Fields[1].MonsterZone[0] = Card(Astellar, CardLocation.MonsterZone, 1);
        Chain(enemy, 0);
        Chain(bot.MonsterZone[1], 1);
        Target(enemy);
        Check(!Accept(trap, 0), "save Woes when Vengeance targets the only opposing monster");
        var removal = duel.Fields[1].SpellZone[0] = Card(5318639, CardLocation.SpellZone, 1);
        Chain(removal, 0);
        Target(trap);
        Check(Accept(trap, 0), "use Woes in response to targeted spell removal");
    }

    private static void ClearBlockers()
    {
        foreach (int threat in new[] { 15291624, 71564252, Phantasmal, Kristya, FossilDyna, VanityFiend })
        {
            foreach (bool disabled in new[] { false, true })
            {
                Start();
                duel.Turn = 2;
                DrawHand(Silvy, InfiniteImpermanence, Witch, MaxxC, AshBlossomJoyousSpring);
                var target = duel.Fields[1].MonsterZone[0] = Card(threat, CardLocation.MonsterZone, 1, disabled);
                var other = duel.Fields[1].MonsterZone[1] = Card(41999284, CardLocation.MonsterZone, 1);
                other.Sequence = 1;
                var main = Idle(true);
                OfferNormal(main, bot.Hand[0]);
                OfferActivation(main, bot.Hand[2], 0);
                OfferActivation(main, bot.Hand[1], 0);
                var pick = ai.OnSelectIdleCmd(main);
                bool spent = pick.Action == MainPhaseAction.MainAction.Activate && pick.Index == 1;
                if (disabled)
                {
                    Check(!spent, "preserve Impermanence against disabled " + threat);
                    continue;
                }
                Check(spent, "activate Impermanence before committing a starter into " + threat);
                bot.Hand.RemoveAt(1);
                Chain(bot.SpellZone[0] = Card(InfiniteImpermanence, CardLocation.SpellZone), 0);
                Check(Select(HintMsg.Disable, 1, 1, other, target).Single() == target,
                    "target the relevant face-up threat over Linkuriboh");
                Finish();
                Check(!ai.HaveSelectedCards(), "release the preemptive negate target");
            }
        }
    }

    // Second own turn after Woes. Rciela paid Tales and was stopped by
    // Combined Assault. Astellar revived and Tales set itself from the GY.
    private static void RecoverResetTales()
    {
        foreach (string scenario in new[] { "live", "reverse", "Ash", "Droll", "disabled", "unoffered" })
        {
            Start();
            duel.Turn = 3;
            ai.OnNewTurn();
            ai.OnNewPhase();
            DrawHand(Vengeance, Astellar, Astellar, Tales, InfiniteImpermanence, MaxxC, Silvy,
                InfiniteImpermanence, Woes, Astellar, Silvy);
            var tales = bot.Hand[3];
            foreach (var card in bot.Hand.Skip(4))
            {
                card.Location = CardLocation.Grave;
                card.Sequence = bot.Graveyard.Count;
                bot.Graveyard.Add(card);
            }
            while (bot.Hand.Count > 2)
                bot.Hand.RemoveAt(2);
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Silvera));
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Rciela));
            var rciela = Card(Rciela, CardLocation.MonsterZone);
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            Chain(rciela, 0);
            Finish(true);
            rciela.Location = CardLocation.Grave;
            bot.Graveyard.Add(rciela);
            tales.Location = CardLocation.Grave;
            Chain(tales, 1);
            Chain(Card(Astellar, CardLocation.Grave), 1);
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
            Finish();
            var astellar = bot.MonsterZone[1] = Card(Astellar, CardLocation.MonsterZone);
            astellar.Sequence = 1;
            astellar.Position = (int)CardPosition.FaceUpDefence;
            bot.MonsterZone[2] = Card(Silvera, CardLocation.MonsterZone);
            bot.MonsterZone[2].Sequence = 2;
            bot.SpellZone[2] = tales;
            tales.Location = CardLocation.SpellZone;
            tales.Sequence = 2;
            tales.Position = (int)CardPosition.FaceDownDefence;
            duel.Fields[1].MonsterZone[0] = Card(Phantasmal, CardLocation.MonsterZone, 1, scenario == "disabled");
            if (scenario == "Droll")
            {
                Chain(Card(94145021, CardLocation.Grave, 1), 0);
                Finish();
            }
            var main = Idle(true);
            if (scenario == "reverse")
                OfferActivation(main, astellar, Astellar * 16);
            if (scenario != "unoffered" && scenario != "Droll")
                OfferActivation(main, tales, 0);
            if (scenario != "reverse")
                OfferActivation(main, astellar, Astellar * 16);
            var action = ai.OnSelectIdleCmd(main);
            bool search = scenario == "live" || scenario == "reverse" || scenario == "Ash";
            Check(action.Action == MainPhaseAction.MainAction.Activate
                && main.ActivableCards[action.Index] == (search ? tales : astellar),
                "preserve the reset Tales search against Phantasmal, " + scenario);
            if (!search)
                continue;
            tales.Position = (int)CardPosition.FaceUpAttack;
            Chain(tales, -Tales * 16);
            if (scenario == "Ash")
            {
                Chain(Card(AshBlossomJoyousSpring, CardLocation.Grave, 1), 0);
                duel.SolvingChainIndex = 2;
                ai.OnChainSolved(2);
                Finish(true);
                WoesToGrave(tales);
                Check(!bot.HasInHand(Rucia) && !ai.HaveSelectedCards(), "Ash leaves no extension queued");
                continue;
            }
            duel.SolvingChainIndex = 1;
            var options = ForestDeckOffer(AzaminaElzette, Elzette, Silvy, Rucia);
            if (scenario == "reverse")
                Array.Reverse(options);
            var target = Select(HintMsg.AddToHand, 1, 1, options).Single();
            Check(target.Id == Rucia, "find the level-four hand extender after Rciela is stopped");
            target.Location = CardLocation.Hand;
            bot.Hand.Add(target);
            Finish();
            WoesToGrave(tales);
            main = Idle(true);
            OfferActivation(main, target, Rucia * 16);
            Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate,
                "use the offered hand summon without another payment");
        }
    }

    private static void PlanAndRecover()
    {
        Start();
        DrawHand(Witch, Silvy, Elzette, AshBlossomJoyousSpring, CalledByTheGrave);
        var main = Idle();
        ClientCard witch = bot.Hand[0], silvy = bot.Hand[1];
        OfferNormal(main, silvy);
        OfferActivation(main, witch, 0);
        OfferActivation(main, bot.Hand[2], Elzette * 16);
        var result = ai.OnSelectIdleCmd(main);
        Check(result.Action == MainPhaseAction.MainAction.Activate && result.Index == 0,
            "choose Witch over competing normal and Elzette");
        Check(PlannerCounter("_alternatives") >= 2 && PlannerCounter("_depth") > 1,
            "compare distinct multi-action lines");
        int searches = PlannerCounter("_searchCount");
        int divergences = PlannerCounter("_divergences");
        bot.Hand.Remove(witch);
        var field = bot.SpellZone[5] = Card(Witch, CardLocation.SpellZone);
        Chain(field, 0);
        Finish(true);
        Check(!ai.HaveSelectedCards() && bot.Hand.Count == 4 && !bot.HasInHand(Astellar),
            "the negated search produces no extra card");
        main = Idle();
        OfferNormal(main, silvy);
        result = ai.OnSelectIdleCmd(main);
        Check(result.Action == MainPhaseAction.MainAction.Summon && result.Index == 0,
            "take the surviving starter after Witch was negated");
        Check(PlannerCounter("_searchCount") > searches && PlannerCounter("_divergences") > divergences,
            "replan after losing the search");
    }

    private static bool Predicts(int id, bool field)
    {
        object state = typeof(WhiteForestExecutor).GetField("_expected",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ai.Executor);
        if (state == null)
            return false;
        if (!field)
            return ((List<int>)state.GetType().GetField("Hand").GetValue(state)).Contains(id);
        foreach (object body in (System.Collections.IEnumerable)state.GetType().GetField("Field").GetValue(state))
            if ((int)body.GetType().GetField("Id").GetValue(body) == id)
                return true;
        return false;
    }

    private static void OfferFilia()
    {
        var main = Idle(true);
        var spell = bot.Hand.First(c => c.Id == Filia);
        OfferActivation(main, spell, 0);
        var action = ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
            "take the offered Filia activation");
        bot.Hand.Remove(spell);
        spell.Location = CardLocation.SpellZone;
        bot.SpellZone[0] = spell;
        ai.OnMove(spell, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
        ai.OnChaining(spell, 0);
        duel.CurrentChain.Add(spell);
        duel.CurrentChainInfo.Add(new ChainInfo(spell, 0, 0));
        duel.LastChainPlayer = 0;
        duel.SolvingChainIndex = 1;
    }

    private static void FiliaOptions()
    {
        foreach (bool spare in new[] { false, true })
        {
            Start();
            duel.Turn = 2;
            if (spare)
                DrawHand(Filia, Woes);
            else
                DrawHand(Filia);
            var victim = duel.Fields[1].MonsterZone[0] = Card(90681088, CardLocation.MonsterZone, 1);
            duel.Fields[1].LifePoints = 1800;
            OfferFilia();
            Check(Predicts(Vengeance, true) && !Predicts(Vengeance, false),
                "Filia puts Vengeance directly on the field against Ponix");
            Check(Card(Vengeance, CardLocation.MonsterZone).Attack - victim.Attack >= duel.Fields[1].LifePoints,
                "printed attack alone covers the remaining LP");
            Check(Select(HintMsg.OperateCard, 1, 1, Card(Diabellze, CardLocation.Deck),
                Card(Vengeance, CardLocation.Deck)).Single().Id == Vengeance, "choose the direct attacker");
            int[] options = spare ? new[] { 1152, 1190 } : new[] { 1190, 1152 };
            Check(options[ai.OnSelectOption(options)] == 1152, "choose the offered summon option by description");
            Finish();
        }

        Start(Diabell);
        duel.Turn = 2;
        DrawHand(Filia, Woes, Curse);
        duel.Fields[1].MonsterZone[0] = Card(90681088, CardLocation.MonsterZone, 1);
        OfferFilia();
        int chosen = Select(HintMsg.OperateCard, 1, 1, Card(Diabellze, CardLocation.Deck),
            Card(Vengeance, CardLocation.Deck)).Single().Id;
        Check(Predicts(chosen, false) && !Predicts(chosen, true), "occupied board preserves the add line");
        Finish();

        Start();
        duel.Turn = 2;
        DrawHand(Filia);
        duel.Fields[1].MonsterZone[0] = Card(90681088, CardLocation.MonsterZone, 1);
        Chain(Card(94145021, CardLocation.Grave, 1), 0);
        Finish();
        OfferFilia();
        Check(Predicts(Vengeance, true) && !Predicts(Vengeance, false),
            "Droll prevents adding but leaves direct summons available");
        Check(Select(HintMsg.OperateCard, 1, 1, Card(Vengeance, CardLocation.Deck)).Single().Id == Vengeance,
            "the legal summon needs no option prompt");
        Finish();

        Start();
        duel.Turn = 2;
        DrawHand(Filia, Woes);
        duel.Fields[1].MonsterZone[0] = Card(42009836, CardLocation.MonsterZone, 1);
        var locked = Idle(true);
        OfferActivation(locked, bot.Hand[0], 0);
        Check(ai.OnSelectIdleCmd(locked).Action != MainPhaseAction.MainAction.Activate,
            "hold Filia when Fossil Dyna prevents both summon lines");

        Start();
        duel.Turn = 2;
        DrawHand(Filia);
        duel.Fields[1].MonsterZone[0] = Card(90681088, CardLocation.MonsterZone, 1);
        duel.Fields[1].LifePoints = 1800;
        OfferFilia();
        Finish(true);
        Check(!ai.HaveSelectedCards(), "a negated Filia has no pending prompts");

        Start();
        duel.Turn = 2;
        DrawHand(Filia);
        duel.Fields[1].MonsterZone[0] = Card(90681088, CardLocation.MonsterZone, 1);
        duel.Fields[1].LifePoints = 1800;
        OfferFilia();
        duel.Fields[1].MonsterZone[0] = null;
        Check(Select(HintMsg.OperateCard, 1, 1, Card(Diabellze, CardLocation.Deck)).Single().Id == Diabellze,
            "accept the replacement offer when the original target disappears");
        Finish();
        Check(!ai.HaveSelectedCards(), "retire the missing option when add becomes mandatory");
    }

    private static void SetFilia()
    {
        foreach (bool drain in new[] { false, true })
        {
            foreach (bool compete in new[] { true, false })
            {
                Start();
                duel.Turn = 3;
                if (compete)
                    DrawHand(Filia, Silvy);
                else
                    DrawHand(Filia);
                var spell = bot.Hand[0];
                bot.Hand.Remove(spell);
                spell.Location = CardLocation.SpellZone;
                spell.Position = (int)CardPosition.FaceDownDefence;
                bot.SpellZone[0] = spell;
                duel.Fields[1].MonsterZone[0] = Card(90681088, CardLocation.MonsterZone, 1);
                duel.Fields[1].LifePoints = 1800;
                if (drain)
                    duel.Fields[1].SpellZone[0] = Card(82732705, CardLocation.SpellZone, 1);
                var main = Idle(true);
                if (compete)
                    OfferNormal(main, bot.Hand.Single());
                OfferActivation(main, spell, 0);
                var pick = ai.OnSelectIdleCmd(main);
                Check(pick.Action == MainPhaseAction.MainAction.Activate && pick.Index == 0,
                    "use the offered set Filia before filling the field, Skill Drain " + drain);
                Check(Predicts(Vengeance, true) && !Predicts(Vengeance, false),
                    "set Filia can summon Vengeance directly");
                object state = typeof(WhiteForestExecutor).GetField("_expected",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ai.Executor);
                var back = (List<int>)state.GetType().GetField("Back").GetValue(state);
                var grave = (List<int>)state.GetType().GetField("Grave").GetValue(state);
                Check(!back.Contains(Filia) && grave.Count(id => id == Filia) == 1
                    && Predicts(Silvy, false) == compete, "spend the set copy once and preserve the normal summon");
                spell.Position = (int)CardPosition.FaceUpAttack;
                ai.OnChaining(spell, 0);
                duel.CurrentChain.Add(spell);
                duel.CurrentChainInfo.Add(new ChainInfo(spell, 0, 0));
                duel.LastChainPlayer = 0;
                duel.SolvingChainIndex = 1;
                Check(Select(HintMsg.OperateCard, 1, 1, Card(Diabellze, CardLocation.Deck),
                    Card(Vengeance, CardLocation.Deck)).Single().Id == Vengeance, "resolve the set source");
                Check(ai.OnSelectOption(new[] { 1190, 1152 }) == 1, "summon Vengeance from the set source");
                Finish();
            }
        }
        Start();
        duel.Turn = 3;
        DrawHand(Silvy);
        var unavailable = bot.SpellZone[0] = Card(Filia, CardLocation.SpellZone);
        unavailable.Position = (int)CardPosition.FaceDownDefence;
        duel.Fields[1].MonsterZone[0] = Card(90681088, CardLocation.MonsterZone, 1);
        duel.Fields[1].LifePoints = 1800;
        var normal = Idle(true);
        OfferNormal(normal, bot.Hand[0]);
        Check(ai.OnSelectIdleCmd(normal).Action == MainPhaseAction.MainAction.Summon,
            "take the available normal when the set card was not offered");
    }

    private static void FiliaSource()
    {
        // The stock list has one copy. Inject a second solely to distinguish
        // source locations when the packet offers just one of the two.
        foreach (bool useSet in new[] { false, true })
        {
            foreach (bool occupy in new[] { false, true })
            {
                if (occupy)
                    Start(Diabell);
                else
                    Start();
                duel.Turn = 3;
                DrawHand(Filia, Woes, Curse);
                var set = bot.SpellZone[0] = Card(Filia, CardLocation.SpellZone);
                set.Position = (int)CardPosition.FaceDownDefence;
                duel.Fields[1].MonsterZone[0] = Card(90681088, CardLocation.MonsterZone, 1);
                duel.Fields[1].LifePoints = 1800;
                var main = Idle(true);
                OfferActivation(main, useSet ? set : bot.Hand[0], 0);
                var pick = ai.OnSelectIdleCmd(main);
                Check(pick.Action == MainPhaseAction.MainAction.Activate && pick.Index == 0,
                    "use the sole offered copy of Filia");
                object state = typeof(WhiteForestExecutor).GetField("_expected",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ai.Executor);
                Check(state != null, "project the Filia activation");
                var back = (List<int>)state.GetType().GetField("Back").GetValue(state);
                var grave = (List<int>)state.GetType().GetField("Grave").GetValue(state);
                Check(back.Contains(Filia) != useSet && Predicts(Filia, false) == useSet
                    && grave.Count(id => id == Filia) == 1, "preserve only the other copy");
                Check(occupy ? Predicts(Vengeance, false) || Predicts(Diabellze, false) : Predicts(Vengeance, true),
                    "source selection preserves the projected add or summon");
            }
        }
    }

    private static void SecondDiabellze()
    {
        foreach (bool fromSet in new[] { false, true })
        {
            Start();
            duel.Turn = 3;
            DrawHand(Filia, Silvy, Diabellze, Vengeance);
            bot.Hand.RemoveAt(3);
            bot.Banished.Add(Card(Vengeance, CardLocation.Removed));
            Check(bot.GetCardCountInDeck(Vengeance) == 0 && bot.GetCardCountInDeck(Diabellze) == 1
                && bot.HasInHand(Diabellze), "stock deck still has one legal Diabellze");
            var spell = bot.Hand.First(c => c.Id == Filia);
            if (fromSet)
            {
                bot.Hand.Remove(spell);
                spell.Location = CardLocation.SpellZone;
                spell.Position = (int)CardPosition.FaceDownDefence;
                bot.SpellZone[0] = spell;
            }
            duel.Fields[1].MonsterZone[0] = Card(90681088, CardLocation.MonsterZone, 1);
            duel.Fields[1].LifePoints = 1800;
            var main = Idle(true);
            OfferNormal(main, bot.Hand.Single(c => c.Id == Silvy));
            OfferActivation(main, spell, 0);
            var pick = ai.OnSelectIdleCmd(main);
            Check(pick.Action == MainPhaseAction.MainAction.Activate && pick.Index == 0,
                "summon the remaining copy before normal summoning Silvy");
            Check(Predicts(Diabellze, true) && Predicts(Diabellze, false) && !Predicts(Vengeance, true),
                "summon the deck copy and leave the other in hand");
            if (!fromSet)
            {
                bot.Hand.Remove(spell);
                spell.Location = CardLocation.SpellZone;
                bot.SpellZone[0] = spell;
                ai.OnMove(spell, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
            }
            spell.Position = (int)CardPosition.FaceUpAttack;
            ai.OnChaining(spell, 0);
            duel.CurrentChain.Add(spell);
            duel.CurrentChainInfo.Add(new ChainInfo(spell, 0, 0));
            duel.LastChainPlayer = 0;
            duel.SolvingChainIndex = 1;
            var remaining = Card(Diabellze, CardLocation.Deck);
            Check(Select(HintMsg.OperateCard, 1, 1, remaining).Single() == remaining,
                "choose the actual deck object");
            Check(ai.OnSelectOption(new[] { 1190, 1152 }) == 1, "summon the second copy directly");
            Finish();
        }
    }

    private static object PlannerField(string name)
    {
        return typeof(WhiteForestExecutor).GetField(name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ai.Executor);
    }

    private static void PlannerLimits()
    {
        var gate = (SemaphoreSlim)typeof(WhiteForestExecutor).GetField("ForestSlots",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
        int permits = gate.CurrentCount;
        Check(permits > 0, "search capacity restored after the preceding checks");
        foreach (bool cancel in new[] { false, true })
        {
            Start();
            DrawHand(Witch, AshBlossomJoyousSpring, AshBlossomJoyousSpring, AshBlossomJoyousSpring, MaxxC);
            var main = Idle();
            var witch = bot.Hand[0];
            OfferActivation(main, witch, 0);
            OfferActivation(main, bot.Hand[4], MaxxC * 16);
            OfferNormal(main, bot.Hand[1]);
            var lifetime = (CancellationTokenSource)PlannerField("_lifetime");
            int held = 0;
            try
            {
                while (gate.Wait(0))
                    held++;
                if (cancel)
                    lifetime.CancelAfter(10);
                var action = ai.OnSelectIdleCmd(main);
                Check(PlannerField("_expected") == null && PlannerField("_committed") == null
                    && !ai.HaveSelectedCards(), "capacity shortage leaves no predicted step or queued choice");
                Check(PlannerCounter("_completedDepth") == 0 && PlannerCounter("_nodes") == 0
                    && PlannerCounter("_searchCount") == 0, "no branch expanded while waiting for capacity");
                Check(PlannerCounter("_timeouts") == (cancel ? 0 : 1), "one deadline per offer packet");
                if (cancel)
                {
                    Check(lifetime.IsCancellationRequested, "cancel a blocked planner independently of its deadline");
                    continue;
                }
                Check(PlannerCounter("_queueMs") >= 100 && PlannerCounter("_elapsedMs") >= PlannerCounter("_queueMs")
                    && PlannerCounter("_elapsedMs") < 1500, "queue wait consumes the decision budget");
                Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
                    "use the offered Witch after the planner times out");
                bot.Hand.Remove(witch);
                witch.Location = CardLocation.SpellZone;
                witch.Sequence = 5;
                bot.SpellZone[5] = witch;
                ai.OnMove(witch, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
                Chain(witch, 0);
                duel.SolvingChainIndex = 1;
                Check(Select(HintMsg.AddToHand, 1, 1, Card(Astellar, CardLocation.Deck),
                    Card(Elzette, CardLocation.Deck)).Single().Id == Elzette,
                    "Witch preserves the Normal Summon when the only defensive choices overlap");
                Finish();
            }
            finally
            {
                if (held > 0)
                    gate.Release(held);
            }
        }
        Check(gate.CurrentCount == permits, "timeout and cancellation do not leak search permits");
    }

    private static void ProtectSilveraMaterial()
    {
        foreach (bool reversed in new[] { false, true })
        {
            Start(Diabell, Silvera);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            duel.Fields[1].MonsterZone[0] = Card(62991792, CardLocation.MonsterZone, 1);
            var boss = bot.MonsterZone[1];
            var material = Card(AzaminaElzette, CardLocation.Grave);
            bot.Graveyard.Add(material);
            var triggers = reversed ? new[] { material, boss } : new[] { boss, material };
            int index = ai.OnSelectChain(triggers, triggers.Select(c => c == boss ? Silvera * 16
                : AzaminaElzette * 16 + 2).ToArray(), new[] { false, false });
            Check(index == Array.IndexOf(triggers, material), "protect the Sinful Spoils search below Silvera");
            Chain(material, 2);
            Check(Accept(boss, 0), "take the flip after the material search");
            Chain(boss, 0);
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
            duel.SolvingChainIndex = 1;
            var reward = Card(Spoils, CardLocation.Deck);
            Check(Select(HintMsg.AddToHand, 1, 1, Card(Vengeance, CardLocation.Deck), reward).Single() == reward,
                "take Spoils when Morrian is already out of the Deck");
            Finish();
        }
    }

    private static void SimultaneousTriggers()
    {
        foreach (bool reverse in new[] { false, true })
        {
            foreach (int synchro in new[] { Diabell, Rciela })
            {
                Start(synchro);
                var boss = bot.MonsterZone[0];
                var material = Card(AzaminaElzette, CardLocation.Grave);
                bot.Graveyard.Add(material);
                bot.Graveyard.Add(Card(Tales, CardLocation.Grave));
                bot.Hand.Add(Card(Woes, CardLocation.Hand));
                var offers = reverse ? new[] { material, boss } : new[] { boss, material };
                var descriptions = offers.Select(c => c == material ? AzaminaElzette * 16 + 2
                    : synchro == Rciela ? Rciela * 16 : 0).ToArray();
                var first = synchro == Diabell ? material : boss;
                var second = first == boss ? material : boss;
                int index = ai.OnSelectChain(offers, descriptions, new[] { false, false });
                Check(index == Array.IndexOf(offers, first), synchro == Diabell
                    ? "protect the material search with Queen's graveyard recovery"
                    : "Rciela still pays her cost before the material search");
                Chain(first, first == material ? 2 : 0);
                if (first == boss)
                {
                    var cost = bot.Hand.Single();
                    Check(Select(HintMsg.ToGrave, 1, 1, cost).Single() == cost, "Rciela pays the offered cost");
                    bot.Hand.Remove(cost);
                    bot.Graveyard.Add(Card(Woes, CardLocation.Grave));
                }
                Check(ai.OnSelectChain(new[] { second }, new[] { descriptions[1 - index] }, new[] { false }) == 0,
                    "accept the remaining trigger at chain link two");
                Chain(second, second == material ? 2 : 0);
                if (second == boss)
                {
                    var tales = bot.Graveyard.Single(c => c.Id == Tales);
                    Check(Select(HintMsg.AddToHand, 1, 1, Card(Witch, CardLocation.Grave), tales).Single() == tales,
                        "Queen targets Tales during activation at link two");
                }
                duel.SolvingChainIndex = first == material ? 1 : 2;
                Check(Select(HintMsg.AddToHand, 1, 1, Card(Spoils, CardLocation.Deck),
                    Card(Morrian, CardLocation.Deck)).Single().Id == Morrian,
                    "Azamina Elzette uses her own resolving link to take Morrian");
                Finish();
                Check(!ai.HaveSelectedCards(), "simultaneous triggers leave no selection behind");
            }
        }
    }

    private static void SaveSecondAnswer()
    {
        const int ChainResonator = 13764881;
        const int PowerViceDragon = 19434243;
        foreach (int answer in new[] { Baronne, Morrian })
        {
            Start(Baronne, Vengeance, Diabellze);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            var trap = bot.SpellZone[0] = Card(Woes, CardLocation.SpellZone);
            trap.Position = (int)CardPosition.FaceDownDefence;
            var starter = duel.Fields[1].MonsterZone[0] = Card(answer == Baronne ? ChainResonator
                : PowerViceDragon, CardLocation.MonsterZone, 1);
            starter.IsSpecialSummoned = answer == Morrian;
            Chain(starter, answer == Baronne ? 0 : 1);
            if (answer == Baronne)
            {
                Check(Accept(bot.MonsterZone[0], 1), "negate the lone Resonator with Baronne");
                Chain(bot.MonsterZone[0], 1);
                Check(!Accept(bot.MonsterZone[1], 1), "do not pay half LP for the same Resonator");
            }
            else
            {
                var morrian = bot.SpellZone[1] = Card(Morrian, CardLocation.SpellZone);
                morrian.Sequence = 1;
                morrian.Position = (int)CardPosition.FaceDownDefence;
                Check(Accept(morrian, 0), "turn the lone Special Summoned starter face-down");
                morrian.Position = (int)CardPosition.FaceUpAttack;
                Chain(morrian, 0);
                Target(starter);
            }
            Check(!Accept(trap, 0), "hold Woes when the only monster is already answered");
            var removal = duel.Fields[1].SpellZone[0] = Card(5318639, CardLocation.SpellZone, 1);
            Chain(removal, 0);
            Target(trap);
            Check(Accept(trap, 0), "use threatened Woes against a subsequent opposing activation");
        }
    }

    private static void ResolveDrawLink(int id, bool negated)
    {
        Chain(Card(id, CardLocation.Grave, 1), 0);
        Check(PlannerField("_expected") == null && PlannerField("_committed") == null,
            "an opposing draw effect retires the earlier recruit and its projected search");
        duel.SolvingChainIndex = 2;
        if (negated)
            duel.NegatedChainIndexList.Add(2);
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
    }

    private static void RecruitSilvy(int draw = 0, bool negated = false)
    {
        var astellar = bot.MonsterZone[0];
        Chain(astellar, 0);
        var payment = bot.Hand.Single(c => c.Id == InfiniteImpermanence);
        Check(Select(HintMsg.ToGrave, 1, 1, payment).Single() == payment,
            "pay Impermanence while Tales is still in the Deck");
        bot.Hand.Remove(payment);
        payment.Location = CardLocation.Grave;
        bot.Graveyard.Add(payment);
        ai.OnMove(payment, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
        if (draw != 0)
            ResolveDrawLink(draw, negated);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.SpSummon, 1, 1, Card(Rucia, CardLocation.Deck),
            Card(Silvy, CardLocation.Deck)).Single().Id == Silvy, "recruit Silvy after paying Astellar");
        var silvy = bot.MonsterZone[1] = Card(Silvy, CardLocation.MonsterZone);
        silvy.Sequence = 1;
        silvy.IsSpecialSummoned = true;
        ai.OnMove(silvy, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
        Finish();
    }

    private static void ChainedDrawPressure()
    {
        const int Fuwalos = 42141493;
        foreach (int draw in new[] { MaxxC, Fuwalos })
        {
            foreach (bool onRecruit in new[] { true, false })
            {
                foreach (bool negated in new[] { true, false })
                {
                    Start(Astellar);
                    DrawHand(InfiniteImpermanence, AshBlossomJoyousSpring, EffectVeiler, MaxxC);
                    duel.LastSummonPlayer = 0;
                    ai.OnSummoning();
                    var main = Idle();
                    OfferActivation(main, bot.MonsterZone[0], Astellar * 16);
                    Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate
                        && PlannerField("_committed") != null && Predicts(Tales, false),
                        "Astellar projects a Tales search before a draw effect appears");
                    RecruitSilvy(onRecruit ? draw : 0, negated);
                    var silvy = bot.MonsterZone[1];
                    Check(Accept(silvy, 0), "take the recruited Silvy trigger");
                    Chain(silvy, 0);
                    if (!onRecruit)
                        ResolveDrawLink(draw, negated);
                    duel.SolvingChainIndex = 1;
                    var tales = Card(Tales, CardLocation.Deck);
                    var woes = Card(Woes, CardLocation.Deck);
                    var choices = negated ? new[] { woes, tales } : new[] { tales, woes };
                    Check(Select(HintMsg.AddToHand, 1, 1, choices).Single() == (negated ? tales : woes),
                        (negated ? "take Tales after negating " : "secure Woes after resolving ")
                        + (draw == MaxxC ? "Maxx C" : "Fuwalos") + (onRecruit ? " on Astellar" : " on Silvy"));
                    Finish();
                }
            }
        }

        Start(Astellar, Silvy);
        DrawHand(Woes);
        Idle();
        Chain(bot.MonsterZone[1], 0);
        ResolveDrawLink(MaxxC, false);
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Woes, CardLocation.Deck),
            Card(Tales, CardLocation.Deck)).Single().Id == Tales, "do not duplicate an available Woes");
        Finish();
    }

    // WF6 astellar-fuwalos, idle packet 20. Keep all eleven Extra Deck offers
    // and both trap slots so the decision must compete with a real Synchro.
    private static MainPhase AfterSilvyMenu(bool offerWoes)
    {
        var main = Idle();
        foreach (var card in bot.ExtraDeck.Reverse())
        {
            if (!card.IsCode(Coral, Malong, TriEdge, Silvera, Rciela))
                continue;
            card.ActionIndex[1] = main.SpecialSummonableCards.Count;
            main.SpecialSummonableCards.Add(card);
        }
        for (int i = 0; i < bot.Hand.Count; i++)
        {
            var card = bot.Hand[i];
            card.Sequence = i;
            if (card.Id != InfiniteImpermanence && !(offerWoes && card.Id == Woes))
                continue;
            card.ActionIndex[4] = main.SpellSetableCards.Count;
            main.SpellSetableCards.Add(card);
        }
        OfferActivation(main, bot.Hand[0], MaxxC * 16);
        return main;
    }

    private static MainPhaseAction AfterSilvyDecision(bool offerWoes, bool blockPlanner)
    {
        if (!blockPlanner)
            return ai.OnSelectIdleCmd(AfterSilvyMenu(offerWoes));
        var gate = (SemaphoreSlim)typeof(WhiteForestExecutor).GetField("ForestSlots",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
        int held = 0;
        try
        {
            while (gate.Wait(0))
                held++;
            int before = PlannerCounter("_timeouts");
            var result = ai.OnSelectIdleCmd(AfterSilvyMenu(offerWoes));
            Check(PlannerCounter("_timeouts") == before + 1, "one timed-out search for the full menu");
            return result;
        }
        finally
        {
            if (held > 0)
                gate.Release(held);
        }
    }

    private static void RecheckWoesAfterRecruitment()
    {
        const int Fuwalos = 42141493;
        foreach (bool blockPlanner in new[] { false, true })
        foreach (var scenario in new[] { "absent", "negated", "disabled", "opposition", "unoffered", "resolved" })
        {
            Start();
            // Reserve the recruit and search from stock, then expose them only
            // as each effect resolves. One Impermanence stays in hand.
            DrawHand(MaxxC, InfiniteImpermanence, Vengeance, Astellar, InfiniteImpermanence, Silvy, Woes);
            var payment = bot.Hand[4];
            var woes = bot.Hand[6];
            while (bot.Hand.Count > 3)
                bot.Hand.RemoveAt(3);
            if (scenario != "absent")
            {
                Chain(Card(Fuwalos, CardLocation.Grave, 1), 0);
                Finish(scenario == "negated");
            }
            var astellar = bot.MonsterZone[2] = Card(Astellar, CardLocation.MonsterZone);
            astellar.Sequence = 2;
            ai.OnMove(astellar, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            Chain(astellar, 0);
            payment.Location = CardLocation.Grave;
            payment.Sequence = 0;
            bot.Graveyard.Add(payment);
            ai.OnMove(payment, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
            duel.SolvingChainIndex = 1;
            var silvy = bot.MonsterZone[1] = Card(Silvy, CardLocation.MonsterZone);
            silvy.Sequence = 1;
            silvy.IsSpecialSummoned = true;
            ai.OnMove(silvy, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
            Finish();
            Chain(silvy, 0);
            duel.SolvingChainIndex = 1;
            bot.Hand.Insert(1, woes);
            woes.Sequence = 1;
            ai.OnMove(woes, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
            Finish();
            if (scenario == "disabled")
            {
                bot.MonsterZone[2] = Card(Astellar, CardLocation.MonsterZone, 0, true);
                bot.MonsterZone[2].Sequence = 2;
            }
            if (scenario == "opposition")
                duel.Fields[1].MonsterZone[0] = Card(46986414, CardLocation.MonsterZone, 1);

            var choice = AfterSilvyDecision(scenario != "unoffered", blockPlanner);
            var main = duel.MainPhase;
            if (scenario != "resolved")
            {
                Check(choice.Action == MainPhaseAction.MainAction.SpSummon,
                    "continue with a Synchro after Silvy, control " + scenario);
                continue;
            }
            Check(choice.Action == MainPhaseAction.MainAction.SetSpell && main.SpellSetableCards[choice.Index] == woes,
                "set the searched Woes before another summon under resolved Fuwalos");
            bot.Hand.Remove(woes);
            bot.SpellZone[0] = woes;
            woes.Location = CardLocation.SpellZone;
            woes.Position = (int)CardPosition.FaceDownDefence;
            woes.Sequence = 0;
            ai.OnMove(woes, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
            Check(AfterSilvyDecision(false, blockPlanner).Action != MainPhaseAction.MainAction.SpSummon,
                "keep Astellar and Silvy for the opponent's turn after setting Woes");
        }
    }

    private static ClientCard[] ForestDeckOffer(params int[] ids)
    {
        var cards = new List<ClientCard>();
        foreach (int id in ids)
        {
            for (int i = 0; i < bot.GetCardCountInDeck(id); i++)
            {
                var card = Card(id, CardLocation.Deck);
                card.Sequence = cards.Count;
                cards.Add(card);
            }
        }
        return cards.ToArray();
    }

    // The subject's WF7 astellar-fuwalos packets 38-42 had a single face-up
    // starter, Impermanence at link two and Woes at link three.
    private static ClientCard ResolveWoesRecruit(string scenario, bool expectSilvy = false)
    {
        Start();
        var spent = new List<int> { Vengeance, InfiniteImpermanence, MaxxC, Silvy, InfiniteImpermanence, Woes };
        int partner = scenario == "Elzette pair" || scenario == "tuner Elzette" ? Elzette : Astellar;
        if (scenario != "no pair")
            spent.Add(partner);
        if (scenario == "no Tales")
            spent.AddRange(new[] { Tales, Tales, Tales });
        if (scenario == "held Tales")
            spent.Add(Tales);
        bool heldSilvy = scenario == "hand only" || scenario == "active Fuwalos"
            || scenario == "negated Fuwalos" || scenario == "expired Fuwalos";
        if (heldSilvy)
            spent.Add(Silvy);
        if (scenario == "hand only")
            spent.Add(Silvy);
        DrawHand(spent.ToArray());
        bot.Hand.Clear();
        if (heldSilvy)
            bot.Hand.Add(Card(Silvy, CardLocation.Hand));
        if (scenario == "hand only")
            bot.Graveyard.Add(Card(Silvy, CardLocation.Grave));
        bot.Hand.Add(Card(Vengeance, CardLocation.Hand));
        if (scenario == "held Tales")
            bot.Hand.Add(Card(Tales, CardLocation.Hand));
        bot.Graveyard.Add(Card(InfiniteImpermanence, CardLocation.Grave));
        bot.Graveyard.Add(Card(MaxxC, CardLocation.Grave));
        var old = bot.MonsterZone[1] = Card(Silvy, CardLocation.MonsterZone);
        old.Sequence = 1;
        old.IsSpecialSummoned = true;
        if (scenario != "no pair")
        {
            bot.MonsterZone[2] = Card(partner, CardLocation.MonsterZone, 0, scenario == "disabled");
            if (scenario == "tuner Elzette")
            {
                using (var stream = new MemoryStream())
                {
                    var writer = new BinaryWriter(stream);
                    writer.Write((int)Query.Type);
                    writer.Write(bot.MonsterZone[2].Data.Type | (int)CardType.Tuner);
                    stream.Position = 0;
                    bot.MonsterZone[2].Update(new BinaryReader(stream), duel);
                }
            }
            bot.MonsterZone[2].Sequence = 2;
        }
        var imperm = bot.SpellZone[1] = Card(InfiniteImpermanence, CardLocation.SpellZone);
        var woes = bot.SpellZone[2] = Card(Woes, CardLocation.SpellZone);
        imperm.Sequence = 1;
        woes.Sequence = 2;
        imperm.Position = woes.Position = (int)CardPosition.FaceDownDefence;
        const int Fuwalos = 42141493;
        if (scenario == "expired Fuwalos")
        {
            Chain(Card(Fuwalos, CardLocation.Grave, 1), 0);
            Finish();
        }
        Chain(old, 0);
        Finish();
        duel.Player = scenario == "own turn" ? 0 : 1;
        duel.Turn = duel.Player == 0 ? 3 : 2;
        ai.OnNewTurn();
        ai.OnNewPhase();
        if (scenario == "active Fuwalos" || scenario == "negated Fuwalos")
        {
            Chain(Card(Fuwalos, CardLocation.Grave, 1), 0);
            Finish(scenario == "negated Fuwalos");
        }
        if (scenario == "earlier Silvera" || scenario == "second Silvera" || partner == Elzette)
        {
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Silvera));
            var previous = WoesSummon(Silvera, 4, CardLocation.Extra);
            var firstTarget = duel.Fields[1].MonsterZone[0] = Card(46986414, CardLocation.MonsterZone, 1);
            Chain(previous, 0);
            firstTarget.Position = (int)CardPosition.FaceDownDefence;
            Finish();
            if (scenario == "earlier Silvera")
                WoesToGrave(previous);
        }
        if (scenario == "spent Silvy")
        {
            Chain(old, 0);
            Finish();
        }
        if (scenario == "Droll" || scenario == "negated Droll")
        {
            Chain(Card(94145021, CardLocation.Grave, 1), 0);
            Finish(scenario == "negated Droll");
        }
        if (scenario == "Rai-Oh")
            duel.Fields[1].MonsterZone[0] = Card(71564252, CardLocation.MonsterZone, 1);
        if (scenario == "Skill Drain")
            duel.Fields[1].SpellZone[0] = Card(82732705, CardLocation.SpellZone, 1);
        if (scenario == "no Silvera")
        {
            foreach (var card in bot.ExtraDeck.Where(c => c.Id == Silvera).ToArray())
                bot.ExtraDeck.Remove(card);
        }

        if (scenario == "negated flip")
            duel.Fields[1].MonsterZone[0] = Card(Baronne, CardLocation.MonsterZone, 1);
        var starter = duel.Fields[1].MonsterZone[2] = Card(59138498, CardLocation.MonsterZone, 1);
        starter.Sequence = 2;
        Chain(starter, 0);
        imperm.Position = (int)CardPosition.FaceUpAttack;
        // The two trap activations in this packet both have description zero.
        Chain(imperm, -imperm.Id * 16);
        Target(starter);
        if (scenario == "live")
            Check(ai.OnSelectChain(new[] { woes }, new[] { 0 }, new[] { false }) == 0,
                "accept the set Woes on the opponent's starter");
        woes.Position = (int)CardPosition.FaceUpAttack;
        Chain(woes, -woes.Id * 16);
        duel.SolvingChainIndex = 3;
        var offers = ForestDeckOffer(Elzette, AzaminaElzette, Astellar, Silvy, Rucia, Diabellze);
        if (scenario == "no offer")
            offers = offers.Where(c => c.Id != Silvy).ToArray();
        if (scenario == "no flip")
            starter.Position = (int)CardPosition.FaceDownDefence;
        if (heldSilvy)
        {
            offers = bot.Hand.Where(c => c.Id == Silvy).Concat(offers).ToArray();
            if (scenario == "active Fuwalos")
                Array.Reverse(offers);
        }
        var recruit = Select(HintMsg.SpSummon, 1, 1, offers).Single();
        Check(recruit.Id == (expectSilvy ? Silvy : AzaminaElzette), "Woes recruit against the live menu, " + scenario);
        bool fromHand = scenario == "hand only" || scenario == "active Fuwalos";
        Check(recruit.Location == (fromHand ? CardLocation.Hand : CardLocation.Deck),
            "account for current draw effects when choosing a Silvy copy, " + scenario);
        return recruit;
    }

    private static ClientCard WoesSummon(int id, int zone, CardLocation from, bool notify = true)
    {
        var card = bot.MonsterZone[zone] = Card(id, CardLocation.MonsterZone);
        card.Sequence = zone;
        if (from == CardLocation.Deck)
            card.Position = (int)CardPosition.FaceUpDefence;
        if (notify)
            ai.OnMove(card, 0, (int)from, 0, (int)CardLocation.MonsterZone);
        duel.LastSummonedCards.Clear();
        ai.CleanSelectMaterials();
        duel.SummoningCards.Add(card);
        duel.LastSummonPlayer = 0;
        ai.OnSpSummoning();
        card.IsSpecialSummoned = true;
        duel.LastSummonedCards.Add(card);
        ai.OnSpSummoned();
        duel.SummoningCards.Clear();
        return card;
    }

    private static void WoesToGrave(ClientCard card)
    {
        var from = card.Location;
        if (from == CardLocation.MonsterZone)
            bot.MonsterZone[card.Sequence] = null;
        else
            bot.SpellZone[card.Sequence] = null;
        card.Location = CardLocation.Grave;
        card.Sequence = bot.Graveyard.Count;
        bot.Graveyard.Add(card);
        ai.OnMove(card, 0, (int)from, 0, (int)CardLocation.Grave);
    }

    private static void ChainSpoilsBeforeRemoval()
    {
        const int Duster = 18144506, HeavyStorm = 19613556, Typhoon = 5318639, Emergency = 60600126;
        foreach (int spell in new[] { Duster, HeavyStorm, Typhoon, Emergency })
        foreach (int recruit in new[] { Silvy, Diabellze, EffectVeiler })
        {
            Start(Silvy);
            DrawHand(recruit, Astellar);
            var spoils = bot.SpellZone[0] = Card(Spoils, CardLocation.SpellZone);
            spoils.Position = (int)CardPosition.FaceDownDefence;
            duel.Player = 1;
            duel.Turn = 2;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var removal = duel.Fields[1].SpellZone[0] = Card(spell, CardLocation.SpellZone, 1);
            Chain(removal, -spell * 16);
            if (spell == Typhoon)
                Target(spoils);
            bool useful = spell != Emergency && recruit != EffectVeiler;
            Check(Accept(spoils, 0) == useful, "use threatened Spoils for an on-summon trigger " + spell + " " + recruit);
            if (!useful)
                continue;
            Chain(spoils, 0);
            duel.SolvingChainIndex = 2;
            Check(Select(HintMsg.SpSummon, 1, 1, bot.Hand[1], bot.Hand[0]).Single() == bot.Hand[0],
                "prioritize the live trigger over Astellar on the opponent's turn");
        }

        foreach (bool disabled in new[] { false, true })
        {
            Start(Silvy, Baronne);
            DrawHand(Silvy, EffectVeiler);
            var spoils = bot.SpellZone[0] = Card(Spoils, CardLocation.SpellZone);
            spoils.Position = (int)CardPosition.FaceDownDefence;
            duel.Player = 1;
            duel.Turn = 2;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var wipe = duel.Fields[1].SpellZone[0] = Card(Duster, CardLocation.SpellZone, 1);
            Chain(wipe, -Duster * 16);
            if (disabled)
                bot.MonsterZone[1] = Card(Baronne, CardLocation.MonsterZone, 0, true);
            Chain(bot.MonsterZone[1], 1);
            Check(Accept(spoils, 0) == disabled, "hold Spoils only behind a live Baronne negate");
        }

        Start(Silvy);
        DrawHand(EffectVeiler);
        var set = bot.SpellZone[0] = Card(Spoils, CardLocation.SpellZone);
        set.Position = (int)CardPosition.FaceDownDefence;
        duel.Player = 1;
        duel.Turn = 2;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Chain(Card(Duster, CardLocation.SpellZone, 1), -Duster * 16);
        Check(!Accept(set, 0), "keep the only Veiler in hand");
    }

    private static void KeepSpoilsRecruitThroughWoes()
    {
        foreach (int previous in new[] { Silvy, Rucia, 0 })
        foreach (bool reversed in new[] { false, true })
        {
            Start();
            DrawHand(Silvy, EffectVeiler);
            ClientCard old = null;
            if (previous != 0)
            {
                old = bot.MonsterZone[2] = Card(previous, CardLocation.MonsterZone);
                old.Sequence = 2;
            }
            else
                bot.MonsterZone[2] = Card(Astellar, CardLocation.MonsterZone);
            var woes = bot.SpellZone[0] = Card(Woes, CardLocation.SpellZone);
            var spoils = bot.SpellZone[1] = Card(Spoils, CardLocation.SpellZone);
            woes.Position = spoils.Position = (int)CardPosition.FaceDownDefence;
            duel.Player = 1;
            duel.Turn = 2;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var wipe = duel.Fields[1].SpellZone[0] = Card(18144506, CardLocation.SpellZone, 1);
            Chain(wipe, -wipe.Id * 16);
            Check(Accept(woes, -Woes * 16), "Woes answers Duster first");
            Chain(woes, -Woes * 16);
            Check(Accept(spoils, 0), "save Spoils above Woes");
            Chain(spoils, 0);
            duel.SolvingChainIndex = 3;
            var recruit = Select(HintMsg.SpSummon, 1, 1, bot.Hand.ToArray()).Single();
            Check(recruit.Id == Silvy, "summon Silvy instead of Veiler");
            bot.Hand.Remove(recruit);
            var fresh = WoesSummon(Silvy, reversed ? 3 : 1, CardLocation.Hand);
            ai.OnChainSolved(3);
            duel.SolvingChainIndex = 2;
            var elzette = Card(AzaminaElzette, CardLocation.Deck);
            Check(Select(HintMsg.SpSummon, 1, 1, Card(Astellar, CardLocation.Deck), elzette).Single() == elzette,
                "recruit the material searcher with Woes");
            var partner = WoesSummon(AzaminaElzette, 0, CardLocation.Deck);
            var extra = bot.ExtraDeck.Where(c => c.IsCode(Rciela, Silvera)).ToArray();
            Check(Select(HintMsg.SpSummon, 1, 1, extra).Single().Id == Rciela, "no monster to flip after Duster");
            var tuners = old == null ? new[] { fresh } : new[] { fresh, old }.OrderBy(c => c.Sequence).ToArray();
            var used = Select(HintMsg.SynchroMaterial, 1, 1, tuners).Single();
            Check(used == (old ?? fresh), "keep the new Silvy only when another tuner can replace it");
            used.OpParam1 = used.Level;
            partner.OpParam1 = partner.Level;
            Check(ai.OnSelectSum(new[] { partner }, new[] { used }, 6, 1, 1, HintMsg.SynchroMaterial, true)
                .Single() == partner, "finish the level-six Woes summon");
        }
    }

    private static void WaitForBaronneOnWipe()
    {
        foreach (int spell in new[] { 18144506, 19613556 })
        foreach (string state in new[] { "protected", "disabled", "negated", "targeted" })
        {
            Start(Diabell, Baronne);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var woes = bot.SpellZone[0] = Card(Woes, CardLocation.SpellZone);
            woes.Position = (int)CardPosition.FaceDownDefence;
            var wipe = duel.Fields[1].SpellZone[0] = Card(spell, CardLocation.SpellZone, 1);
            Chain(wipe, -spell * 16);
            var baronne = bot.MonsterZone[1];
            if (state == "disabled")
                baronne = bot.MonsterZone[1] = Card(Baronne, CardLocation.MonsterZone, 0, true);
            Chain(baronne, 1);
            if (state == "negated")
                duel.NegatedChainIndexList.Add(2);
            if (state == "targeted")
            {
                Chain(Card(5318639, CardLocation.SpellZone, 1), -5318639 * 16);
                Target(woes);
            }
            Check(Accept(woes, -Woes * 16) == (state != "protected"),
                "keep Woes behind a live Baronne negate on an empty field, " + spell + " " + state);
            if (state != "protected")
                continue;
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
            Finish(true);
            duel.Fields[1].MonsterZone[0] = Card(46986414, CardLocation.MonsterZone, 1);
            Check(Accept(woes, -Woes * 16), "Woes answers a later uncovered threat");
        }
    }

    private static void SecureTunerBeforePayment()
    {
        foreach (bool reversed in new[] { false, true })
        {
            Start();
            DrawHand(Witch, Astellar, AshBlossomJoyousSpring, MaxxC, EffectVeiler);
            var main = Idle();
            var witch = bot.Hand[0];
            var astellar = bot.Hand[1];
            OfferNormal(main, astellar);
            OfferActivation(main, witch, 0);
            Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate,
                "search a tuner before exposing the only spell to an Astellar negate");
            bot.Hand.Remove(witch);
            witch.Location = CardLocation.SpellZone;
            witch.Sequence = 5;
            bot.SpellZone[5] = witch;
            ai.OnMove(witch, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
            Chain(witch, 0);
            duel.SolvingChainIndex = 1;
            var offers = ForestDeckOffer(Elzette, Silvy, Astellar, Diabellze, AzaminaElzette, Rucia);
            if (reversed)
                Array.Reverse(offers);
            var rucia = Select(HintMsg.AddToHand, 1, 1, offers).Single();
            Check(rucia.Id == Rucia, "Rucia can summon alongside Astellar without a payment");
            rucia.Location = CardLocation.Hand;
            bot.Hand.Add(rucia);
            ai.OnMove(rucia, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
            Finish();
            bot.Hand.Remove(astellar);
            bot.MonsterZone[0] = astellar = Card(Astellar, CardLocation.MonsterZone);
            ai.OnMove(astellar, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            main = Idle();
            OfferActivation(main, astellar, Astellar * 16);
            OfferActivation(main, rucia, Rucia * 16);
            var move = ai.OnSelectIdleCmd(main);
            Check(move.Action == MainPhaseAction.MainAction.Activate && main.ActivableCards[move.Index] == rucia,
                "Rucia first keeps Astellar available after the Synchro");
            Chain(rucia, 0);
            duel.SolvingChainIndex = 1;
            bot.Hand.Remove(rucia);
            WoesSummon(Rucia, 1, CardLocation.Hand);
            Finish();
            Check(Special(TriEdge, Silvera, Rciela) == Rciela, "combine Astellar and Rucia into Rciela");
        }
    }

    private static void RcielaPaymentWindow()
    {
        foreach (string state in new[] { "old", "absent", "fresh", "set", "removed", "negated", "higher link" })
        {
            Start(Diabell, Vengeance, Diabellze, Rciela);
            bool payTales = state != "old" && state != "absent";
            bool previous = state == "old" || state == "removed";
            DrawHand(previous ? new[] { Tales, payTales ? Tales : InfiniteImpermanence }
                : new[] { payTales ? Tales : InfiniteImpermanence });
            if (previous)
            {
                var old = bot.Hand[0];
                bot.Hand.Remove(old);
                bot.SpellZone[0] = old;
                old.Location = CardLocation.SpellZone;
                ai.OnMove(old, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
                Chain(old, 0);
                Finish();
                WoesToGrave(old);
            }
            duel.Player = 1;
            duel.Turn = 2;
            ai.OnNewTurn();
            ai.OnNewPhase();
            bot.Graveyard.Add(Card(AzaminaElzette, CardLocation.Grave));
            var cost = bot.Hand.Single();
            if (state == "set")
            {
                bot.Hand.Remove(cost);
                bot.SpellZone[0] = cost;
                cost.Location = CardLocation.SpellZone;
                cost.Position = (int)CardPosition.FaceDownDefence;
            }
            Chain(bot.MonsterZone[3], 0);
            Check(Select(HintMsg.ToGrave, 1, 1, cost).Single() == cost, "use the offered Rciela cost");
            if (state == "set")
                WoesToGrave(cost);
            else
            {
                bot.Hand.Remove(cost);
                cost.Location = CardLocation.Grave;
                bot.Graveyard.Add(cost);
                ai.OnMove(cost, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
            }
            if (state == "negated")
            {
                Chain(Card(AshBlossomJoyousSpring, CardLocation.Grave, 1), 0);
                duel.SolvingChainIndex = 2;
                duel.NegatedChainIndexList.Add(1);
                ai.OnChainSolved(2);
                Finish();
                Check(bot.Graveyard.Contains(cost) && Accept(cost, 1) && !ai.HaveSelectedCards(),
                    "Ash stops Rciela without undoing payment or the separate Tales reset");
                continue;
            }
            if (state == "removed" || state == "higher link")
            {
                Chain(Card(state == "removed" ? 24508238 : MaxxC, CardLocation.Grave, 1), 0);
                duel.SolvingChainIndex = 2;
                if (state == "removed")
                {
                    bot.Graveyard.Remove(cost);
                    bot.Banished.Add(cost);
                    cost.Location = CardLocation.Removed;
                    ai.OnMove(cost, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
                }
                ai.OnChainSolved(2);
            }
            duel.SolvingChainIndex = 1;
            var offers = ForestDeckOffer(Woes, Tales, Witch, EffectVeiler, Elzette, Rucia);
            Check(Select(HintMsg.AddToHand, 1, 1, offers).Single().Id ==
                (payTales && state != "removed" ? EffectVeiler : Tales),
                "only the surviving Tales paid for this Rciela can reset, " + state);
            Finish();
        }
    }

    private static void SearchVeilerWithRciela()
    {
        foreach (string state in new[] { "main", "reversed", "unavailable", "own turn", "end" })
        {
            Start(Diabell, Vengeance, Diabellze, Rciela);
            DrawHand(Tales);
            duel.Player = state == "own turn" ? 0 : 1;
            duel.Turn = duel.Player == 1 ? 2 : 3;
            duel.Phase = state == "end" ? DuelPhase.End : DuelPhase.Main1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            bot.Graveyard.Add(Card(AzaminaElzette, CardLocation.Grave));
            var payment = bot.Hand.Single();
            Chain(bot.MonsterZone[3], 0);
            bot.Hand.Remove(payment);
            payment.Location = CardLocation.Grave;
            bot.Graveyard.Add(payment);
            ai.OnMove(payment, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
            duel.SolvingChainIndex = 1;
            var options = ForestDeckOffer(Tales, Woes, Astellar, Elzette, Rucia, Witch).ToList();
            var veiler = Card(EffectVeiler, CardLocation.Deck);
            if (state != "unavailable")
                options.Add(veiler);
            if (state == "reversed")
                options.Reverse();
            var reward = Select(HintMsg.AddToHand, 1, 1, options.ToArray()).Single();
            Check(state == "main" || state == "reversed" ? reward == veiler : reward.Id == Tales,
                "Rciela searches Veiler alongside a renewable Tales only in the opposing Main Phase, " + state);
            Finish();
            Check(Accept(payment, 1), "keep the Tales reset after Rciela resolves");
        }
    }

    private static void RetainWoesForAstellar()
    {
        foreach (bool reversed in new[] { false, true })
        {
            Start(Diabell, Baronne, Rciela);
            DrawHand(Woes, InfiniteImpermanence, EffectVeiler, CalledByTheGrave);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var woes = bot.SpellZone[0] = bot.Hand[0];
            bot.Hand.Remove(woes);
            woes.Location = CardLocation.SpellZone;
            woes.Position = (int)CardPosition.FaceDownDefence;
            var imperm = bot.Hand[0];
            var astellar = Card(Astellar, CardLocation.Grave);
            bot.Graveyard.Add(astellar);
            var threat = duel.Fields[1].MonsterZone[0] = Card(19434243, CardLocation.MonsterZone, 1);
            Chain(threat, 1);
            Chain(bot.MonsterZone[2], 0);
            var payments = new[] { bot.Hand[2], woes, imperm };
            if (reversed)
                Array.Reverse(payments);
            Check(Select(HintMsg.ToGrave, 1, 1, payments).Single() == imperm,
                "keep live Woes over a redundant Impermanence for Rciela");
            bot.Hand.Remove(imperm);
            imperm.Location = CardLocation.Grave;
            bot.Graveyard.Add(imperm);
            ai.OnMove(imperm, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
            Chain(astellar, 1);
            Check(!Accept(woes, -Woes * 16), "wait for Astellar before recruiting a tuner");
            if (reversed)
            {
                Chain(Card(5318639, CardLocation.SpellZone, 1), -5318639 * 16);
                Target(woes);
                Check(Accept(woes, -Woes * 16), "targeted Woes cannot wait for revival");
                continue;
            }
            duel.SolvingChainIndex = 3;
            bot.Graveyard.Remove(astellar);
            WoesSummon(Astellar, 3, CardLocation.Grave);
            ai.OnChainSolved(3);
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
            Finish();
            Check(Accept(woes, -Woes * 16), "take the live Woes offer after Astellar arrives");
            Chain(woes, -Woes * 16);
            duel.SolvingChainIndex = 1;
            Check(Select(HintMsg.SpSummon, 1, 1, ForestDeckOffer(Astellar, Rucia, Silvy, Elzette)).Single().Id == Rucia,
                "supply the missing level four for Silvera");
        }
    }

    private static void RecycleForWoes()
    {
        foreach (string state in new[] { "live", "reverse", "no grave target", "no offer", "threatened" })
        {
            Start(Diabell);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var woes = bot.SpellZone[0] = Card(Woes, CardLocation.SpellZone);
            woes.Position = (int)CardPosition.FaceDownDefence;
            var silvy = Card(Silvy, CardLocation.Grave);
            var rciela = Card(Rciela, CardLocation.Grave);
            bot.Graveyard.Add(silvy);
            bot.Graveyard.Add(Card(Elzette, CardLocation.Grave));
            if (state != "no grave target")
                bot.Graveyard.Add(rciela);
            duel.Fields[1].MonsterZone[0] = Card(62991792, CardLocation.MonsterZone, 1);
            if (state == "no offer")
            {
                Check(Accept(woes, -Woes * 16), "do not wait for an unoffered recovery");
                continue;
            }
            var options = state == "reverse" ? new[] { silvy, woes } : new[] { woes, silvy };
            int index = ai.OnSelectChain(options, options.Select(c => c == silvy ? Silvy * 16 + 1 : 0).ToArray(),
                new[] { false, false });
            Check(index >= 0 && options[index] == (state == "no grave target" ? woes : silvy),
                "recycle a graveyard Synchro before Woes without returning Queen, " + state);
            if (state == "no grave target")
                continue;
            Chain(silvy, 1);
            Check(Select(HintMsg.ToDeck, 1, 1, bot.MonsterZone[0], rciela).Single() == rciela,
                "return the graveyard Rciela");
            Target(rciela);
            if (state == "threatened")
            {
                Chain(Card(5318639, CardLocation.SpellZone, 1), -5318639 * 16);
                Target(woes);
                Check(Accept(woes, -Woes * 16), "targeted Woes cannot wait for Silvy");
                continue;
            }
            Check(!Accept(woes, -Woes * 16), "do not chain Woes above the tuner revival");
            bot.Graveyard.Remove(rciela);
            bot.Graveyard.Remove(silvy);
            bot.MonsterZone[1] = Card(Silvy, CardLocation.MonsterZone, 0, true);
            bot.MonsterZone[1].Sequence = 1;
            Finish();
            duel.ChainTargets.Clear();
            Check(Accept(woes, -Woes * 16), "Woes is live once the negated tuner is on board");
            Chain(woes, -Woes * 16);
            duel.SolvingChainIndex = 1;
            Check(Select(HintMsg.SpSummon, 1, 1, ForestDeckOffer(Rucia, Silvy, Astellar, AzaminaElzette))
                .Single().Id == AzaminaElzette, "supply a level two with a material trigger");
        }
    }

    private static void ChoosePaymentBeforeWipe()
    {
        foreach (int spell in new[] { 18144506, 19613556, 60600126 })
        foreach (bool reversed in new[] { false, true })
        foreach (bool duplicate in new[] { false, true })
        {
            Start(Diabell);
            DrawHand(duplicate ? new[] { Woes, Tales, Tales } : new[] { Woes, InfiniteImpermanence });
            duel.Turn = 4;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var woes = bot.SpellZone[0] = bot.Hand[0];
            var payment = bot.SpellZone[1] = bot.Hand[1];
            bot.Hand.Remove(woes);
            bot.Hand.Remove(payment);
            woes.Location = payment.Location = CardLocation.SpellZone;
            woes.Position = payment.Position = (int)CardPosition.FaceDownDefence;
            payment.Sequence = 1;
            Chain(Card(spell, CardLocation.SpellZone, 1), -spell * 16);
            Check(Accept(bot.MonsterZone[0], 1), "Queen responds with two sets");
            Chain(bot.MonsterZone[0], 1);
            var menu = new List<ClientCard> { woes, payment };
            if (duplicate)
                menu.Insert(0, bot.Hand.Single());
            if (reversed)
                menu.Reverse();
            ClientCard choice = Select(HintMsg.ToGrave, 1, 1, menu.ToArray()).Single();
            if (spell == 60600126)
                Check(duplicate ? choice.Id == Tales : choice == woes, "do not sacrifice a safe set Imperm");
            else
                Check(choice == payment, "spend a doomed set before hand copies and live Woes");
        }
    }

    private static void StormModes()
    {
        const int Storm = 14532163, DarkMagicAttack = 2314238;
        foreach (int mode in new[] { 1, 0, -1, 2 })
        {
            Start(Diabell);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var woes = bot.SpellZone[0] = Card(Woes, CardLocation.SpellZone);
            woes.Position = (int)CardPosition.FaceDownDefence;
            var morrian = Card(Morrian, CardLocation.Grave);
            bot.Graveyard.Add(morrian);
            int spell = mode == 2 ? DarkMagicAttack : Storm;
            if (spell == DarkMagicAttack)
                duel.Fields[1].MonsterZone[0] = Card(46986414, CardLocation.MonsterZone, 1);
            Chain(Card(spell, CardLocation.SpellZone, 1), -spell * 16);
            if (mode == 0 || mode == 1)
                duel.CurrentChainInfo[0].Announces.Add(Storm * 16 + mode);
            Chain(bot.MonsterZone[0], 1);
            Check(Accept(morrian, 1) == (mode <= 0), "wait only for a public back-row wipe, mode " + mode);
            Check(Accept(woes, -Woes * 16) == (mode > 0), "use Woes only for the threatened zone, mode " + mode);
        }
    }

    private static void ResetMorrianAfterRemoval()
    {
        foreach (int spell in new[] { 18144506, 19613556, 60600126 })
        {
            Start(Diabell);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var woes = bot.SpellZone[0] = Card(Woes, CardLocation.SpellZone);
            woes.Position = (int)CardPosition.FaceDownDefence;
            var morrian = bot.SpellZone[1] = Card(Morrian, CardLocation.SpellZone);
            morrian.Position = (int)CardPosition.FaceDownDefence;
            morrian.Sequence = 1;
            var queen = bot.MonsterZone[0];
            var wipe = duel.Fields[1].SpellZone[0] = Card(spell, CardLocation.SpellZone, 1);
            Chain(wipe, -spell * 16);
            Check(Accept(queen, 1), "Queen responds before the back row is lost");
            Chain(queen, 1);
            Check(Select(HintMsg.ToGrave, 1, 1, woes, morrian).Single() == morrian,
                "pay Morrian before set Woes");
            WoesToGrave(morrian);
            if (spell == 60600126)
            {
                Check(Accept(morrian, 1), "reset above a harmless search");
                continue;
            }
            Check(!Accept(morrian, 1), "avoid resetting Morrian into pending wipe " + spell);
            Check(Accept(woes, -Woes * 16), "Woes can still chain before the wipe");
            Chain(woes, -Woes * 16);
            duel.SolvingChainIndex = 3;
            ai.OnChainSolved(3);
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
            WoesToGrave(woes);
            Finish();
            Check(Accept(morrian, 1), "reset Morrian at the next safe window");
        }
    }

    private static void WoesUnderRemoval()
    {
        const int Duster = 18144506, HeavyStorm = 19613556, Typhoon = 5318639, Emergency = 60600126;
        foreach (bool reversed in new[] { false, true })
        foreach (int spell in new[] { Duster, HeavyStorm, Typhoon, Emergency })
        {
            Start(Diabell);
            DrawHand(Tales, Woes);
            duel.Turn = 4;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Diabell));
            var queen = bot.MonsterZone[0];
            var tales = bot.Hand[0];
            var woes = bot.SpellZone[2] = bot.Hand[1];
            bot.Hand.Remove(woes);
            woes.Location = CardLocation.SpellZone;
            woes.Position = (int)CardPosition.FaceDownDefence;
            woes.Sequence = 2;
            duel.Fields[1].MonsterZone[0] = Card(69247929, CardLocation.MonsterZone, 1);
            var activation = duel.Fields[1].SpellZone[0] = Card(spell, CardLocation.SpellZone, 1);
            Chain(activation, -spell * 16);
            if (spell == Typhoon)
                Target(woes);
            Check(ai.OnSelectChain(new[] { woes, queen }, new[] { 0, Diabell * 16 + 1 }, new[] { false, false }) == 1,
                "respond with Queen first");
            Chain(queen, 1);
            var payments = reversed ? new[] { woes, tales } : new[] { tales, woes };
            Check(Select(HintMsg.ToGrave, 1, 1, payments).Single() == tales,
                "pay Tales and keep set Woes live in either offer order");
            bot.Hand.Remove(tales);
            tales.Location = CardLocation.Grave;
            bot.Graveyard.Add(tales);
            ai.OnMove(tales, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
            Check(Accept(woes, -Woes * 16) == (spell != Emergency),
                "save Woes above Queen only if the earlier spell leaves it safe, " + spell);
        }
    }

    private static void WaitForFirstSilvera()
    {
        Start(Diabell, Baronne);
        duel.Turn = 2;
        duel.Player = 1;
        ai.OnNewTurn();
        ai.OnNewPhase();
        var queen = bot.MonsterZone[0];
        var woes = bot.SpellZone[0] = Card(Woes, CardLocation.SpellZone);
        woes.Position = (int)CardPosition.FaceDownDefence;
        var tales = Card(Tales, CardLocation.Hand);
        bot.Hand.Add(tales);
        var astellar = Card(Astellar, CardLocation.Grave);
        bot.Graveyard.Add(astellar);
        var enemy = duel.Fields[1].MonsterZone[0] = Card(59138498, CardLocation.MonsterZone, 1);
        Chain(enemy, 0);
        Check(Accept(queen, 1), "Queen responds to the first monster");
        Chain(queen, 1);
        Check(Select(HintMsg.ToGrave, 1, 1, tales, woes).Single() == tales, "pay Tales and preserve Woes");
        bot.Hand.Remove(tales);
        tales.Location = CardLocation.Grave;
        bot.Graveyard.Add(tales);
        Check(!Accept(woes, -Woes * 16), "wait for Queen before using Woes");
        duel.SolvingChainIndex = 2;
        var tuner = Select(HintMsg.SpSummon, 1, 1, bot.ExtraDeck.Where(c => c.IsCode(Silvera, Rciela)).ToArray()).Single();
        Check(tuner.Id == Silvera, "recruit the first Silvera with Queen");
        bot.ExtraDeck.Remove(tuner);
        var first = WoesSummon(Silvera, 2, CardLocation.Extra);
        ai.OnChainSolved(2);
        Finish();
        Chain(first, 0);
        Chain(astellar, 1);
        Chain(tales, 1);
        Check(!Accept(woes, -Woes * 16), "wait through the simultaneous first flip and recovery triggers");
        var removal = duel.Fields[1].SpellZone[0] = Card(5318639, CardLocation.SpellZone, 1);
        Chain(removal, -removal.Id * 16);
        Target(woes);
        Check(Accept(woes, -Woes * 16), "chain threatened Woes to removal even during a pending flip");
    }

    private static void SecondSilveraFromWoes()
    {
        foreach (string scenario in new[] { "live", "reverse", "Silvy only", "no tuner", "no Astellar", "no flip", "no Silvera" })
        {
            Start(Diabell, Baronne);
            duel.Turn = 2;
            duel.Player = 1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            foreach (int id in new[] { Diabell, Baronne, Silvera })
                bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == id));
            var previous = WoesSummon(Silvera, 2, CardLocation.Extra);
            var prior = duel.Fields[1].MonsterZone[0] = Card(46986414, CardLocation.MonsterZone, 1);
            Chain(previous, 0);
            prior.Position = (int)CardPosition.FaceDownDefence;
            Finish();
            if (scenario != "no Astellar")
                WoesSummon(Astellar, 3, CardLocation.Grave);
            if (scenario == "no Silvera")
                foreach (var copy in bot.ExtraDeck.Where(c => c.Id == Silvera).ToArray())
                    bot.ExtraDeck.Remove(copy);
            var woes = bot.SpellZone[0] = Card(Woes, CardLocation.SpellZone);
            var threat = duel.Fields[1].MonsterZone[1] = Card(59138498, CardLocation.MonsterZone, 1);
            threat.Sequence = 1;
            Chain(threat, 0);
            Check(Accept(woes, -Woes * 16), "use Woes after the first flip resolved");
            Chain(woes, -Woes * 16);
            duel.SolvingChainIndex = 2;
            if (scenario == "no flip")
                threat.Position = (int)CardPosition.FaceDownDefence;
            var offers = ForestDeckOffer(AzaminaElzette, Elzette, Silvy, Rucia);
            if (scenario == "reverse")
                Array.Reverse(offers);
            if (scenario == "Silvy only" || scenario == "no tuner")
                offers = offers.Where(c => c.Id != Rucia && (scenario != "no tuner" || c.Id != Silvy)).ToArray();
            var pick = Select(HintMsg.SpSummon, 1, 1, offers).Single();
            bool flip = scenario == "live" || scenario == "reverse" || scenario == "Silvy only";
            Check(pick.Id == (flip ? (scenario == "Silvy only" ? Silvy : Rucia) : AzaminaElzette),
                "match the recruit to revived Astellar and the current threat, " + scenario);
            if (!flip)
                continue;
            var tuner = WoesSummon(pick.Id, 4, CardLocation.Deck);
            Check(ai.OnSelectYesNo(Woes * 16 + 2), "take the second Synchro");
            var menu = bot.ExtraDeck.Where(c => c.IsCode(Diabell, Rciela, Silvera)).ToArray();
            var boss = Select(HintMsg.SpSummon, 1, 1, menu).Single();
            Check(boss.Id == Silvera, "take another flip over a second Queen");
            Check(Select(HintMsg.SynchroMaterial, 1, 1, tuner).Single() == tuner, "use the recruited tuner");
            WoesToGrave(tuner);
            WoesToGrave(bot.MonsterZone[3]);
            bot.ExtraDeck.Remove(boss);
            var second = WoesSummon(Silvera, 3, CardLocation.Extra);
            ai.OnChainSolved(2);
            WoesToGrave(woes);
            Finish();
            Check(Accept(second, 0) && bot.MonsterZone[2] == previous, "use the new Silvera and retain the first");
        }
    }

    private static void WoesFollowUp()
    {
        foreach (string control in new[] { "no pair", "disabled", "Droll", "Rai-Oh", "Skill Drain", "no Tales",
            "held Tales", "spent Silvy", "tuner Elzette", "own turn", "no Silvera", "no offer", "no flip" })
            ResolveWoesRecruit(control);

        foreach (string scenario in new[] { "live", "negated Droll", "earlier Silvera", "second Silvera", "Elzette pair",
            "negated flip", "hand only", "active Fuwalos", "expired Fuwalos", "negated Fuwalos",
            "missed move", "no Silvera offer", "removed" })
        {
            var recruit = ResolveWoesRecruit(scenario, true);
            if (recruit.Location == CardLocation.Hand)
                bot.Hand.Remove(recruit);
            var old = bot.MonsterZone[1];
            var partner = bot.MonsterZone[2];
            var fresh = WoesSummon(Silvy, scenario == "negated Droll" ? 0 : 3,
                recruit.Location, scenario != "missed move");
            Check(ai.OnSelectYesNo(Woes * 16 + 2), "take the optional Woes Synchro");
            // A prior Silvera also enables Queen using the same level two.
            var extra = bot.ExtraDeck.Where(c => c.Id == Rciela || c.Id == Silvera
                && scenario != "no Silvera offer" || c.Id == Diabell && bot.MonsterZone[4] != null).ToArray();
            if (scenario == "second Silvera")
                Array.Reverse(extra);
            var pick = Select(HintMsg.SpSummon, 1, 1, extra).Single();
            Check(pick.Id == (scenario == "no Silvera offer" ? Rciela : Silvera),
                "take Silvera only when offered, " + scenario);
            var tuners = new[] { fresh, old }.OrderBy(c => c.Sequence).ToArray();
            Check(Select(HintMsg.SynchroMaterial, 1, 1, tuners).Single() == old,
                "spend the original Silvy and preserve the recruit, " + scenario);
            old.OpParam1 = old.Level;
            partner.OpParam1 = partner.Level;
            Check(ai.OnSelectSum(new[] { partner }, new[] { old }, 6, 1, 1,
                HintMsg.SynchroMaterial, true).Single() == partner, "complete the original level-six pair");
            WoesToGrave(old);
            WoesToGrave(partner);
            bot.ExtraDeck.Remove(pick);
            var boss = WoesSummon(pick.Id, 1, CardLocation.Extra);
            ai.OnChainSolved(3);
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
            WoesToGrave(bot.SpellZone[1]);
            WoesToGrave(bot.SpellZone[2]);
            Finish();
            duel.ChainTargets.Clear();
            duel.LastChainTargets.Clear();

            if (scenario == "removed")
            {
                WoesToGrave(fresh);
                fresh = WoesSummon(Silvy, 3, CardLocation.Deck);
            }
            if (boss.Id == Silvera && scenario != "removed")
            {
                var triggers = scenario == "second Silvera" ? new[] { boss, fresh } : new[] { fresh, boss };
                int first = ai.OnSelectChain(triggers, triggers.Select(c => c.Id * 16).ToArray(),
                    new[] { false, false });
                Check(first == 0 || first == 1, "accept a simultaneous Silvera or fresh Silvy trigger");
                Check(triggers[first] == (scenario == "missed move" ? boss : fresh),
                    "put the surviving Silvy search below Silvera, " + scenario);
                Chain(triggers[first], 0);
                Check(Accept(triggers[1 - first], 0), "accept the other simultaneous trigger");
                Chain(triggers[1 - first], 0);
                if (scenario == "negated flip")
                {
                    Chain(duel.Fields[1].MonsterZone[0], 1);
                    duel.SolvingChainIndex = 3;
                    duel.NegatedChainIndexList.Add(2);
                    WoesToGrave(boss);
                    ai.OnChainSolved(3);
                }
                duel.SolvingChainIndex = 2;
                if (triggers[first] == fresh)
                {
                    ai.OnChainSolved(2);
                    duel.SolvingChainIndex = 1;
                }
            }
            else
            {
                Check(Accept(fresh, 0), "take an independent Silvy search");
                Chain(fresh, 0);
                duel.SolvingChainIndex = 1;
            }
            var searches = ForestDeckOffer(Woes, Tales, Witch, Spoils);
            bool recover = scenario != "removed" && scenario != "no Silvera offer" && scenario != "missed move";
            Check(Select(HintMsg.AddToHand, 1, 1, searches).Single().Id == (recover ? Tales : Witch),
                "recover Tales only for the surviving Woes recruit, " + scenario);
            if (duel.SolvingChainIndex == 2)
                ai.OnChainSolved(2);
            Finish();
        }
    }

    private static void CapacityAfterCommit()
    {
        Start();
        DrawHand(Astellar, InfiniteImpermanence, AshBlossomJoyousSpring, EffectVeiler, MaxxC);
        var first = Idle();
        OfferNormal(first, bot.Hand[0]);
        Check(ai.OnSelectIdleCmd(first).Action == MainPhaseAction.MainAction.Summon
            && Predicts(Astellar, true) && PlannerField("_committed") != null,
            "accept the planned Normal Summon before blocking the next packet");
        bot.Hand.RemoveAt(0);
        var astellar = bot.MonsterZone[0] = Card(Astellar, CardLocation.MonsterZone);
        ai.OnMove(astellar, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        var second = Idle();
        OfferActivation(second, astellar, Astellar * 16);
        int divergences = PlannerCounter("_divergences");
        int searches = PlannerCounter("_searchCount");
        var gate = (SemaphoreSlim)typeof(WhiteForestExecutor).GetField("ForestSlots",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
        int held = 0;
        try
        {
            while (gate.Wait(0))
                held++;
            Check(ai.OnSelectIdleCmd(second).Action == MainPhaseAction.MainAction.Activate
                && PlannerCounter("_timeouts") == 1 && PlannerCounter("_searchCount") == searches,
                "Astellar can still activate when capacity expires before capture");
            Check(PlannerField("_committed") == null && !ai.HaveSelectedCards(),
                "the blocked packet queues no prompt");
            Check(PlannerField("_expected") == null, "capacity expiry retires the previous packet prediction");
        }
        finally
        {
            if (held > 0)
                gate.Release(held);
        }
        RecruitSilvy();
        Special(Rciela);
        Check(PlannerCounter("_searchCount") > searches && PlannerCounter("_divergences") == divergences,
            "a later packet cannot diverge from a prediction lost at capacity expiry");
    }

    private static void CompletedChoiceTimeout()
    {
        // Use the real search result at a deterministic deadline boundary.
        // Scheduling a thread during a particular beam layer would be unstable.
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.NonPublic;
        var search = typeof(WhiteForestExecutor).GetMethod("Search", flags);
        var timeout = typeof(WhiteForestExecutor).GetMethod("Timeout", flags);
        foreach (bool witch in new[] { true, false })
        {
            Start();
            DrawHand(witch ? Witch : Astellar, InfiniteImpermanence, MaxxC, EffectVeiler, AshBlossomJoyousSpring);
            var main = Idle();
            if (witch)
                OfferActivation(main, bot.Hand[0], 0);
            else
                OfferNormal(main, bot.Hand[0]);
            var choice = search.Invoke(ai.Executor, new object[] { main });
            Check(choice != null && choice.GetType().GetField("First").GetValue(choice) != null
                && PlannerCounter("_completedDepth") > 0, "compare a fully evaluated first move at expiry");
            var result = timeout.Invoke(ai.Executor, new[] { choice });
            Check(witch ? result == null : result == choice,
                "defer a hand Witch at expiry but retain a completed Normal Summon");
        }
    }

    private static void DrawPressure()
    {
        foreach (bool negated in new[] { false, true })
        {
            Start();
            DrawHand(Witch, Spoils, Tales, Witch, Witch);
            Chain(Card(MaxxC, CardLocation.Grave, 1), 0);
            Finish(negated);
            var main = Idle();
            var witch = bot.Hand[0];
            OfferActivation(main, witch, 0);
            Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate,
                "start with the offered field spell under draw pressure");
            bot.Hand.Remove(witch);
            witch.Location = CardLocation.SpellZone;
            witch.Sequence = 5;
            bot.SpellZone[5] = witch;
            ai.OnMove(witch, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
            Chain(witch, 0);
            duel.SolvingChainIndex = 1;
            var starter = Select(HintMsg.AddToHand, 1, 1, Card(Astellar, CardLocation.Deck),
                Card(Silvy, CardLocation.Deck), Card(Elzette, CardLocation.Deck)).Single();
            Check(negated ? starter.Id != Silvy : starter.Id == Silvy,
                "prefer the free Silvy search only after Maxx C resolves");
            Finish();

            Start(Silvy);
            Idle();
            Chain(Card(MaxxC, CardLocation.Grave, 1), 0);
            Finish(negated);
            Chain(bot.MonsterZone[0], 0);
            duel.SolvingChainIndex = 1;
            var follow = Select(HintMsg.AddToHand, 1, 1, Card(Tales, CardLocation.Deck),
                Card(Woes, CardLocation.Deck), Card(Witch, CardLocation.Deck)).Single();
            Check(follow.Id == (negated ? Witch : Woes), "reserve the recruit for the opponent's turn under Maxx C");
            Finish();
        }

        Start();
        DrawHand(Witch, Silvy, AshBlossomJoyousSpring, MaxxC, EffectVeiler);
        var opening = Idle();
        OfferActivation(opening, bot.Hand[0], 0);
        OfferNormal(opening, bot.Hand[1]);
        var pick = ai.OnSelectIdleCmd(opening);
        Check(pick.Action == MainPhaseAction.MainAction.Summon && pick.Index == 0,
            "use Silvy before Witch to keep a second starter");
    }

    private static void SetOffer(MainPhase main, ClientCard card)
    {
        card.ActionIndex[3] = main.MonsterSetableCards.Count;
        main.MonsterSetableCards.Add(card);
    }

    private static void EmergencyDefense()
    {
        const int Linkuriboh = 41999284;
        foreach (bool canPay in new[] { true, false })
        {
            Start();
            duel.Turn = 4;
            bot.LifePoints = 1700;
            DrawHand(Diabellze, Elzette, InfiniteImpermanence);
            var elzette = bot.Hand[1];
            var impermanence = bot.Hand[2];
            var blocker = duel.Fields[1].MonsterZone[0] = Card(Phantasmal, CardLocation.MonsterZone, 1, !canPay);
            var other = duel.Fields[1].MonsterZone[1] = Card(Linkuriboh, CardLocation.MonsterZone, 1);
            other.Sequence = 1;
            Check(blocker.Attack == 5000 && other.Attack == 300, "known attackers threaten lethal");
            var main = Idle(true);
            OfferNormal(main, elzette);
            SetOffer(main, elzette);
            if (canPay)
            {
                OfferActivation(main, impermanence, 0);
                OfferActivation(main, elzette, Elzette * 16);
                var action = ai.OnSelectIdleCmd(main);
                Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1,
                    "keep the only Elzette payment instead of negating a field monster");
                Chain(elzette, 0);
                Check(Select(HintMsg.ToGrave, 1, 1, impermanence).Single() == impermanence,
                    "pay with the actual trap offered from hand");
                Finish();
            }
            else
            {
                bot.Hand.Remove(impermanence);
                bot.Graveyard.Add(Card(InfiniteImpermanence, CardLocation.Grave));
                var action = ai.OnSelectIdleCmd(main);
                Check(action.Action == MainPhaseAction.MainAction.SetMonster && action.Index == 0,
                    "set Elzette to absorb the largest attack when its payment is gone");
            }
        }

        foreach (int life in new[] { 400, 8000, 1700 })
        {
            Start();
            duel.Turn = 4;
            bot.LifePoints = life;
            DrawHand(life == 1700 ? AshBlossomJoyousSpring : Elzette);
            var ids = life == 400 ? new[] { Baronne, Baronne, Diabellze } : new[] { Phantasmal, Linkuriboh };
            for (int i = 0; i < ids.Length; i++)
            {
                var attacker = duel.Fields[1].MonsterZone[i] = Card(ids[i], CardLocation.MonsterZone, 1);
                attacker.Sequence = i;
            }
            var main = Idle(true);
            OfferNormal(main, bot.Hand[0]);
            SetOffer(main, bot.Hand[0]);
            Check(ai.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.SetMonster,
                "hold the card if the set is unnecessary, insufficient or spends the last Ash");
        }
    }

    public static int Main(string[] args)
    {
        try
        {
            NamedCardsManager.Init(args[0]);
            PromptOwnership();
            MaterialsAndInteraction();
            FreshSilvera();
            SilveraAgainstImmunity();
            PayThenRecover();
            LocksAndTurnReset();
            WitchLimits();
            BattleDamage();
            MorrianCost();
            ConserveReplies();
            ClearBlockers();
            RecoverResetTales();
            PlanAndRecover();
            FiliaOptions();
            SetFilia();
            FiliaSource();
            PlannerLimits();
            CompletedChoiceTimeout();
            ChainedDrawPressure();
            RecheckWoesAfterRecruitment();
            WoesFollowUp();
            WaitForFirstSilvera();
            SecureTunerBeforePayment();
            SearchVeilerWithRciela();
            RcielaPaymentWindow();
            RetainWoesForAstellar();
            RecycleForWoes();
            ChoosePaymentBeforeWipe();
            ResetMorrianAfterRemoval();
            StormModes();
            WaitForBaronneOnWipe();
            ChainSpoilsBeforeRemoval();
            KeepSpoilsRecruitThroughWoes();
            WoesUnderRemoval();
            SecondSilveraFromWoes();
            CapacityAfterCommit();
            SimultaneousTriggers();
            ProtectSilveraMaterial();
            SaveSecondAnswer();
            DrawPressure();
            EmergencyDefense();
            SecondDiabellze();
            Console.WriteLine("WhiteForest synthetic decisions and prompt checks passed: " + checkedCount);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
