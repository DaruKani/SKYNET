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

    public static int Main(string[] args)
    {
        try
        {
            NamedCardsManager.Init(args[0]);
            PromptOwnership();
            MaterialsAndInteraction();
            PayThenRecover();
            LocksAndTurnReset();
            WitchLimits();
            BattleDamage();
            MorrianCost();
            ConserveReplies();
            ClearBlockers();
            PlanAndRecover();
            FiliaOptions();
            SetFilia();
            FiliaSource();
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
