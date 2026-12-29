// These are synthetic decisions and prompt checks. They do not execute Lua.
// In a VS Developer PowerShell from the repository root, with an isolated WindBot build in $bin:
// $db = (Resolve-Path DeckWorkshop/Data/standard/cards.cdb).Path
// csc /nologo /langversion:6 /platform:x64 "/r:$bin/WindBot.exe" "/out:$bin/WhiteForestAzaminaChecks.exe" WindBot/Tools/Executors/WhiteForestAzamina/WhiteForestAzaminaChecks.cs
// Push-Location $bin
// try { & .\WhiteForestAzaminaChecks.exe $db } finally { Pop-Location }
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
using static WindBot.Game.AI.Decks.WhiteForestAzaminaExecutor.CardId;

internal static class WhiteForestAzaminaChecks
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
        if (card.Data == null || location != CardLocation.MonsterZone && location != CardLocation.Hand
            && location != CardLocation.SpellZone)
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
        var deck = File.ReadAllLines("Decks/AI_WhiteForestAzamina.ydk");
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
        ai.Executor = new WhiteForestAzaminaExecutor(ai, duel);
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
        var field = typeof(WhiteForestAzaminaExecutor).GetField(name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (field == null || field.FieldType != typeof(int))
            throw new InvalidOperationException("Missing planner diagnostic " + name);
        return (int)field.GetValue(ai.Executor);
    }

    private static void DrawHand(params int[] ids)
    {
        var remaining = File.ReadAllLines("Decks/AI_WhiteForestAzamina.ydk").SkipWhile(s => s != "#main")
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

    private static bool Flag(string name)
    {
        return (bool)typeof(WhiteForestAzaminaExecutor).GetField(name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(ai.Executor);
    }

    private static void WitchLimits()
    {
        Start();
        var witch = bot.SpellZone[5] = Card(Witch, CardLocation.SpellZone);
        Chain(witch, 0);
        Finish(true);
        Check(!Flag("_darkLocked"), "a negated field search imposes no DARK lock");

        Start();
        Chain(bot.SpellZone[5] = Card(Witch, CardLocation.SpellZone), 0);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectYesNo(Witch * 16 + 3), "take Witch search with available targets");
        Check(!Flag("_darkLocked"), "selecting yes alone does not impose a lock");
        var added = Card(Astellar, CardLocation.Hand);
        bot.Hand.Add(added);
        ai.OnMove(added, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        Finish();
        Check(Flag("_darkLocked"), "Witch added a monster");
        var gaze = bot.SpellZone[0] = Card(Gaze, CardLocation.SpellZone);
        bot.Graveyard.Add(Card(Magician, CardLocation.Grave));
        duel.Player = 1;
        Check(!Accept(gaze, 0), "Gaze respects the current turn Witch lock");
        ai.OnNewTurn();
        Check(!Flag("_darkLocked"), "DARK lock expires at turn change");
        Check(Accept(gaze, 0), "Gaze can summon Dragoon after the lock expires");
    }


    private static void DeceptionIntoHallowed()
    {
        Start(Rciela, Diabell, Baronne);
        var deception = bot.SpellZone[0] = Card(Deception, CardLocation.SpellZone);
        Chain(deception, 0);
        Check(Select(HintMsg.Release, 1, 1, bot.MonsterZone[2], bot.MonsterZone[1], bot.MonsterZone[0])
            .Single().Id == Rciela, "tribute Rciela before the two bosses");
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(AzaminaElzette, CardLocation.Deck),
            Card(Hallowed, CardLocation.Deck)).Single().Id == Hallowed, "Deception obtains the Fusion spell");
        Finish();

        Start();
        bot.Graveyard.Add(Card(Silvy, CardLocation.Grave));
        bot.Graveyard.Add(Card(Rciela, CardLocation.Grave));
        deception = bot.SpellZone[0] = Card(Deception, CardLocation.SpellZone);
        Chain(bot.SpellZone[1] = Card(Hallowed, CardLocation.SpellZone), 0);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.SpSummon, 1, 1, Card(Ilia, CardLocation.Extra),
            Card(Sol, CardLocation.Extra), Card(Mu, CardLocation.Extra)).Single().Id == Mu,
            "Mu connects to the revivable level four tuner");
        Check(Select(HintMsg.ToGrave, 1, 1, Card(Morrian, CardLocation.Hand), deception).Single() == deception,
            "consume Deception for the first Fusion");
        Finish();
        Chain(Card(Mu, CardLocation.MonsterZone), 0);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Morrian, CardLocation.Deck),
            Card(Wanted, CardLocation.Deck)).Single().Id == Wanted, "Mu finds WANTED");
        Finish();

        Start(Mu, Silvy);
        Check(Special(Baronne) == Baronne, "Baronne converts Mu into a return target");
        Start(Baronne);
        var mu = Card(Mu, CardLocation.Grave);
        bot.Graveyard.Add(mu);
        var elzette = Card(AzaminaElzette, CardLocation.Grave);
        bot.Graveyard.Add(elzette);
        Chain(Card(Hallowed, CardLocation.Grave), 1);
        Check(Select(HintMsg.ToDeck, 1, 1, elzette, mu).Single() == mu, "Hallowed recycles Mu before Elzette");
        Finish();
    }

    private static void ResolveWanted()
    {
        Start(Baronne);
        DrawHand(Wanted, Hallowed, Witch, InfiniteImpermanence, AshBlossomJoyousSpring);
        var wanted = bot.Hand[0];
        Check(!Accept(wanted, 0), "reserve WANTED as the second Hallowed cost");
        bot.Hand.RemoveAt(1);
        Chain(bot.SpellZone[0] = Card(Hallowed, CardLocation.SpellZone), 0);
        Check(Accept(wanted, 0), "chain WANTED to the second Hallowed");
        bot.Hand.Remove(wanted);
        wanted = bot.SpellZone[1] = Card(Wanted, CardLocation.SpellZone);
        Chain(wanted, 0);
        duel.SolvingChainIndex = 2;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Vengeance, CardLocation.Deck),
            Card(BlackWitch, CardLocation.Deck)).Single().Id == BlackWitch, "resolve link two for Black Witch");
        bot.Hand.Add(Card(BlackWitch, CardLocation.Hand));
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.SpSummon, 1, 1, Card(Sol, CardLocation.Extra),
            Card(Ilia, CardLocation.Extra)).Single().Id == Ilia, "resolve link one for Ilia");
        Check(Select(HintMsg.ToGrave, 1, 1, Card(Morrian, CardLocation.Hand), wanted).Single() == wanted,
            "use the resolved WANTED still on the field");
        Finish();
        Check(!ai.HaveSelectedCards(), "release both links' prompts");
    }

    private static void MagicianSetup()
    {
        Start(BlackWitch, Diabell);
        Check(Special(Magician) == Magician, "access Gaze by banishing Black Witch");
        Check(Select(HintMsg.Remove, 1, 1, bot.MonsterZone[0]).Single().Id == BlackWitch, "pay the offered banish");
        Start(Magician, Diabell);
        Chain(bot.MonsterZone[0], 0);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Gaze, CardLocation.Deck)).Single().Id == Gaze,
            "take Gaze before tributing Magician");
        Finish();
        Chain(bot.SpellZone[0] = Card(Deception, CardLocation.SpellZone), 0);
        Check(Select(HintMsg.Release, 1, 1, bot.MonsterZone[1], bot.MonsterZone[0]).Single().Id == Magician,
            "tribute Magician and preserve Queen");
        Finish();
        Start(Diabell, Baronne, Diabellze, Ilia, Vengeance);
        duel.Player = 1;
        var magician = Card(Magician, CardLocation.Grave);
        bot.Graveyard.Add(magician);
        Chain(bot.SpellZone[1] = Card(Gaze, CardLocation.SpellZone), 0);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.ToDeck, 1, 1, magician).Single() == magician, "return Magician to Extra");
        ClientCard dragoon = bot.ExtraDeck.Single(c => c.IsCode(Dragoon));
        Check(Select(HintMsg.SpSummon, 1, 1, dragoon).Single() == dragoon,
            "choose the actual Dragoon printing from the starting Extra Deck");
        Finish();
        Start(Dragoon);
        duel.Player = 1;
        Chain(duel.Fields[1].MonsterZone[0] = Card(Silvy, CardLocation.MonsterZone, 1), 0);
        Check(!Accept(bot.MonsterZone[0], 1), "Dragoon cannot negate with no discard");
        bot.Hand.Add(Card(Tales, CardLocation.Hand));
        Check(Accept(bot.MonsterZone[0], 1), "live discard enables Dragoon");
    }

    private static void FusionMaterials()
    {
        Start(Diabellze);
        var elzette = Card(AzaminaElzette, CardLocation.Hand);
        var tuner = Card(Silvy, CardLocation.Hand);
        bot.Hand.Add(elzette);
        bot.Hand.Add(tuner);
        Chain(bot.SpellZone[0] = Card(Spoils, CardLocation.SpellZone), 0);
        duel.SolvingChainIndex = 1;
        var pair = Select(HintMsg.FusionMaterial, 2, 2, bot.MonsterZone[0], tuner, elzette);
        Check(pair.Contains(elzette) && pair.Contains(tuner), "use a spare Illusion and Spellcaster before Diabellze");
        Finish();
    }

    private static void RedirectedPayments()
    {
        foreach (bool all in new[] { false, true })
        {
            Start();
            duel.Fields[1].SpellZone[0] = Card(all ? 30241314 : 81674782, CardLocation.SpellZone, 1);
            DrawHand(Hallowed, Deception, AshBlossomJoyousSpring);
            var main = Idle();
            OfferActivation(main, bot.Hand[0], Hallowed * 16);
            var act = ai.OnSelectIdleCmd(main);
            Check((act.Action == MainPhaseAction.MainAction.Activate) == !all,
                "Hallowed can send Deception under Dimensional Fissure but not Macro Cosmos");
        }
        Start();
        duel.Fields[1].SpellZone[0] = Card(81674782, CardLocation.SpellZone, 1);
        DrawHand(Hallowed, Vengeance, AshBlossomJoyousSpring);
        var idle = Idle();
        OfferActivation(idle, bot.Hand[0], Hallowed * 16);
        Check(ai.OnSelectIdleCmd(idle).Action != MainPhaseAction.MainAction.Activate,
            "a redirected monster payment cannot reach the graveyard");
    }

    private static void ConserveIlia()
    {
        foreach (bool search in new[] { false, true })
        {
            Start(Ilia);
            duel.Turn = 2;
            duel.Player = 1;
            var gaia = duel.Fields[1].SpellZone[0] = Card(CrimsonGaia, CardLocation.SpellZone, 1);
            ai.OnChaining(gaia, 1);
            duel.CurrentChain.Add(gaia);
            duel.CurrentChainInfo.Add(new ChainInfo(gaia, 1, search ? CrimsonGaia * 16 : 0));
            duel.LastChainPlayer = 1;
            Check(Accept(bot.MonsterZone[0], 0) == search, "reserve Ilia for the search on Crimson Gaia");
        }
    }

    private static void PreserveMorrian()
    {
        Start(Diabell, Baronne, Diabellze, Ilia);
        var morrian = Card(Morrian, CardLocation.Hand);
        bot.Hand.Add(morrian);
        var gaze = Card(Gaze, CardLocation.Hand);
        bot.Hand.Add(gaze);
        var curse = Card(Curse, CardLocation.Grave);
        var filia = Card(Filia, CardLocation.Grave);
        var imperm = Card(InfiniteImpermanence, CardLocation.Grave);
        bot.Graveyard.Add(curse);
        bot.Graveyard.Add(filia);
        bot.Graveyard.Add(imperm);
        var vengeance = Card(Vengeance, CardLocation.Grave);
        bot.Graveyard.Add(vengeance);
        Chain(vengeance, 0);
        Check(Select(HintMsg.Remove, 1, 1, gaze, filia).Single() == filia, "avoid spending Gaze for Vengeance");
        bot.Graveyard.Remove(filia);
        Check(Select(0, 1, 1, morrian, curse, imperm).Single() == curse,
            "second trap prompt has no hint and should preserve Morrian in hand");
        Finish(true);
        Check(!ai.HaveSelectedCards(), "retire the Vengeance cost prompts after negation");
    }

    private static void ProtectSpoils()
    {
        Start(Diabell, Diabellze, Vengeance);
        bot.Hand.Add(Card(Silvy, CardLocation.Hand));
        var spoils = bot.SpellZone[0] = Card(Spoils, CardLocation.SpellZone);
        spoils.Position = (int)CardPosition.FaceDownDefence;
        duel.Turn = 2;
        duel.Player = 1;
        duel.Phase = DuelPhase.Draw;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Check(!Accept(spoils, 0), "keep Spoils on an empty opposing draw phase");
        duel.Phase = DuelPhase.Main1;
        ai.OnNewPhase();
        var removal = duel.Fields[1].SpellZone[0] = Card(5318639, CardLocation.SpellZone, 1);
        Chain(removal, 0);
        duel.CurrentChainInfo.Last().Targets.Add(spoils);
        duel.ChainTargets.Add(spoils);
        duel.LastChainTargets.Add(spoils);
        Check(Accept(spoils, 0), "use a live Fusion before targeted removal resolves");
    }

    private static void PlanAndRecover()
    {
        Start();
        DrawHand(Elzette, InfiniteImpermanence, AshBlossomJoyousSpring,
            AshBlossomJoyousSpring, CalledByTheGrave);
        var main = Idle();
        OfferNormal(main, bot.Hand[0]);
        OfferActivation(main, bot.Hand[0], Elzette * 16);
        var picked = ai.OnSelectIdleCmd(main);
        Check(picked.Action == MainPhaseAction.MainAction.Activate && picked.Index == 0,
            "special summon and search before using the normal");
        Check(PlannerCounter("_alternatives") >= 2 && PlannerCounter("_depth") > 1,
            "compare distinct multi-action lines");
        int searches = PlannerCounter("_searchCount");
        int divergences = PlannerCounter("_divergences");
        var elzette = bot.Hand[0];
        Chain(elzette, 0);
        Check(Select(HintMsg.ToGrave, 1, 1, bot.Hand[4], bot.Hand[1]).Single() == bot.Hand[1],
            "preserve Called by the Grave under an expected hand trap");
        bot.Hand.RemoveAt(1);
        bot.Graveyard.Add(Card(InfiniteImpermanence, CardLocation.Grave));
        Chain(Card(AshBlossomJoyousSpring, CardLocation.Grave, 1), 0);
        duel.SolvingChainIndex = 2;
        ai.OnChainSolved(2);
        Finish(true);
        Check(!ai.HaveSelectedCards() && bot.Hand.Count == 4 && !bot.HasInHand(Silvy),
            "negation keeps the cost and adds no Silvy");
        main = Idle();
        OfferNormal(main, elzette);
        ai.OnSelectIdleCmd(main);
        Check(PlannerCounter("_searchCount") > searches && PlannerCounter("_divergences") > divergences,
            "replan after the lost search");

        foreach (bool protectedLine in new[] { false, true })
        {
            Start(Elzette, Silvy);
            DrawHand(Tales, AshBlossomJoyousSpring, AshBlossomJoyousSpring,
                protectedLine ? CalledByTheGrave : AshBlossomJoyousSpring);
            bot.Graveyard.Add(Card(InfiniteImpermanence, CardLocation.Grave));
            Chain(Card(Elzette, CardLocation.Hand), 0);
            Finish();
            duel.LastSummonPlayer = 0;
            ai.OnSummoning();
            Chain(bot.MonsterZone[1], 0);
            Finish();
            Check(Special(TriEdge, Rciela) == Rciela, "prefer the available Rciela search");
            var pair = Select(HintMsg.SynchroMaterial, 2, 2, bot.MonsterZone[1], bot.MonsterZone[0]);
            Check(pair.Contains(bot.MonsterZone[0]) && pair.Contains(bot.MonsterZone[1]), "use both legal materials");
            bot.Graveyard.Add(Card(Elzette, CardLocation.Grave));
            bot.Graveyard.Add(Card(Silvy, CardLocation.Grave));
            bot.MonsterZone[1] = null;
            var rciela = bot.MonsterZone[0] = Card(Rciela, CardLocation.MonsterZone);
            // GameBehavior clears a completed material selection when the summon starts.
            ai.CleanSelectMaterials();
            duel.SummoningCards.Add(rciela);
            ai.OnSpSummoning();
            duel.SummoningCards.Clear();
            Chain(rciela, 0);
            Check(Select(HintMsg.ToGrave, 1, 1, bot.Hand.Where(c => c.IsSpell()).ToArray()).Single().Id == Tales,
                "pay Tales to keep the protected line available");
            bot.Hand.RemoveAt(0);
            bot.Graveyard.Add(Card(Tales, CardLocation.Grave));
            duel.SolvingChainIndex = 1;
            var result = Select(HintMsg.AddToHand, 1, 1, Card(Witch, CardLocation.Deck),
                Card(AzaminaElzette, CardLocation.Deck)).Single();
            Check(result.Id == (protectedLine ? AzaminaElzette : Witch),
                "Rciela weighs the longer Magician setup against a guarded Witch line");
        }
    }

    private static bool Predicts(int id, bool field)
    {
        object state = typeof(WhiteForestAzaminaExecutor).GetField("_expected",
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
                object state = typeof(WhiteForestAzaminaExecutor).GetField("_expected",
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
                object state = typeof(WhiteForestAzaminaExecutor).GetField("_expected",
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

    private static void ResolveSearchLock()
    {
        const int colossus = 15291624;
        const int hamon = 50251045;
        foreach (bool negate in new[] { false, true })
        {
            Start();
            duel.Turn = 2;
            DrawHand(Hallowed, Tales, Witch, AshBlossomJoyousSpring, Deception);
            var deception = bot.SpellZone[0] = bot.Hand.Last();
            bot.Hand.Remove(deception);
            deception.Location = CardLocation.SpellZone;
            var blocker = duel.Fields[1].MonsterZone[0] = Card(colossus, CardLocation.MonsterZone, 1);
            var larger = duel.Fields[1].MonsterZone[1] = Card(hamon, CardLocation.MonsterZone, 1);
            larger.Sequence = 1;
            var main = Idle(true);
            var spell = bot.Hand[0];
            OfferActivation(main, bot.Hand[2], 0);
            OfferActivation(main, spell, Hallowed * 16);
            OfferNormal(main, bot.Hand[3]);
            var action = ai.OnSelectIdleCmd(main);
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1,
                "Hallowed before a blocked Witch search");
            Check(Predicts(Sol, true) && !Predicts(Ilia, true), "plan a send past destruction protection");
            bot.Hand.Remove(spell);
            spell.Location = CardLocation.SpellZone;
            bot.SpellZone[1] = spell;
            Chain(spell, 0);
            duel.SolvingChainIndex = 1;
            var sol = bot.ExtraDeck.Single(c => c.Id == Sol);
            Check(Select(HintMsg.SpSummon, 1, 1, Card(Ilia, CardLocation.Extra),
                Card(Mu, CardLocation.Extra), sol).Single() == sol, "commit the offered Sol");
            Check(Select(HintMsg.ToGrave, 1, 1, deception).Single() == deception, "pay the face-up Deception");
            bot.SpellZone[0] = bot.SpellZone[1] = null;
            foreach (var paid in new[] { spell, deception })
            {
                paid.Location = CardLocation.Grave;
                bot.Graveyard.Add(paid);
            }
            bot.ExtraDeck.Remove(sol);
            bot.MonsterZone[0] = sol = Card(Sol, CardLocation.MonsterZone);
            Finish();
            Check(Accept(sol, 0), "take the summon trigger against Colossus");
            Chain(sol, 0);
            Check(Select(HintMsg.ToGrave, 1, 1, larger, sol, blocker).Single() == blocker,
                "remove the live blocker before the larger attacker");
            int searches = PlannerCounter("_searchCount");
            if (!negate)
                duel.Fields[1].MonsterZone[0] = null;
            Finish(negate);
            main = Idle(true);
            OfferActivation(main, bot.Hand.Single(c => c.Id == Witch), 0);
            var follow = ai.OnSelectIdleCmd(main);
            Check((follow.Action == MainPhaseAction.MainAction.Activate) == !negate,
                "search only after observing that Sol cleared the restriction");
            Check(PlannerCounter("_searchCount") > searches && !ai.HaveSelectedCards(),
                "rebuild after the target prompt without an old selection");
        }

        Start(Sol);
        duel.Fields[1].MonsterZone[0] = Card(colossus, CardLocation.MonsterZone, 1, true);
        duel.Fields[1].MonsterZone[1] = Card(hamon, CardLocation.MonsterZone, 1);
        Chain(bot.MonsterZone[0], 0);
        Check(Select(HintMsg.ToGrave, 1, 1, duel.Fields[1].MonsterZone[0],
            duel.Fields[1].MonsterZone[1]).Single().Id == hamon, "no priority for a disabled blocker");
        Finish();
        duel.Player = 1;
        duel.Turn++;
        duel.Phase = DuelPhase.Standby;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Chain(bot.MonsterZone[0], 1);
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Deception, CardLocation.Grave),
            Card(Hallowed, CardLocation.Grave)).Single().Id == Hallowed, "Sol standby recovery uses its own prompt");
        Finish();
    }

    private static void SetValley(bool disabled)
    {
        var valley = Card(Necrovalley, CardLocation.SpellZone, 1, disabled);
        valley.Sequence = 5;
        duel.Fields[1].SpellZone[5] = valley;
    }

    private static void GraveWanted()
    {
        const int colossus = 15291624;
        foreach (int mode in new[] { 0, 1, 2, 3 })
        {
            Start();
            duel.Turn = 2;
            DrawHand(Hallowed, Wanted, BlackWitch);
            var hallowed = bot.Hand[0];
            var wanted = bot.Hand[1];
            var witch = bot.Hand[2];
            bot.Hand.Remove(witch);
            witch.Location = CardLocation.Grave;
            bot.Graveyard.Add(witch);
            if (mode == 3)
            {
                Chain(Card(94145021, CardLocation.Grave, 1), 0);
                Finish();
            }
            else
                duel.Fields[1].MonsterZone[0] = Card(colossus, CardLocation.MonsterZone, 1);
            if (mode == 1 || mode == 2)
                SetValley(mode == 2);
            var main = Idle(true);
            OfferActivation(main, hallowed, Hallowed * 16);
            OfferActivation(main, wanted, Wanted * 16);
            var action = ai.OnSelectIdleCmd(main);
            Check(action.Action == MainPhaseAction.MainAction.Activate && main.ActivableCards[action.Index] == hallowed,
                "Hallowed can still use the Quick-Play as payment");
            Check(Predicts(BlackWitch, false) == (mode != 1) && !Predicts(Vengeance, false),
                "only forecast the grave add when available " + mode);
            bot.Hand.Remove(hallowed);
            hallowed.Location = CardLocation.SpellZone;
            bot.SpellZone[0] = hallowed;
            Chain(hallowed, 0);
            Check(Accept(wanted, 0) == (mode != 1), "respond to Hallowed only with live recovery " + mode);
            if (mode == 1)
            {
                Finish(true);
                continue;
            }
            bot.Hand.Remove(wanted);
            wanted.Location = CardLocation.SpellZone;
            wanted.Sequence = 1;
            bot.SpellZone[1] = wanted;
            Chain(wanted, 0);
            duel.SolvingChainIndex = 2;
            Check(Select(HintMsg.AddToHand, 1, 1, witch).Single() == witch,
                "recover the offered grave copy under a Deck lock");
            bot.Graveyard.Remove(witch);
            witch.Location = CardLocation.Hand;
            bot.Hand.Add(witch);
            ai.OnChainSolved(2);
            duel.SolvingChainIndex = 1;
            var fusions = bot.ExtraDeck.Where(c => c.IsCode(Mu, Ilia, Sol)).ToArray();
            var chosen = Select(HintMsg.SpSummon, 1, 1, fusions).Single();
            if (mode != 3)
                Check(chosen.Id == Sol, "send the visible Colossus with Sol");
            Check(Select(HintMsg.ToGrave, 1, 1, wanted).Single() == wanted,
                "pay with the resolved WANTED on the field");
            Finish();
        }

        Start();
        DrawHand(Wanted, BlackWitch);
        var target = bot.Hand[1];
        bot.Hand.Remove(target);
        target.Location = CardLocation.Grave;
        bot.Graveyard.Add(target);
        duel.Fields[1].MonsterZone[0] = Card(colossus, CardLocation.MonsterZone, 1);
        var idle = Idle();
        OfferActivation(idle, bot.Hand[0], Wanted * 16);
        Check(ai.OnSelectIdleCmd(idle).Action == MainPhaseAction.MainAction.Activate
            && Predicts(BlackWitch, false), "standalone WANTED recovers Black Witch from the grave");
    }

    private static void TargetedWanted()
    {
        foreach (bool threatened in new[] { false, true })
        foreach (int lockMode in new[] { 0, 1, 2 })
        {
            Start();
            duel.Turn = 3;
            duel.Player = 1;
            DrawHand(Wanted, Curse, Hallowed, BlackWitch);
            var wanted = bot.SpellZone[1] = bot.Hand[0];
            var curse = bot.SpellZone[2] = bot.Hand[1];
            bot.Hand.Remove(wanted);
            bot.Hand.Remove(curse);
            wanted.Location = curse.Location = CardLocation.SpellZone;
            wanted.Position = curse.Position = (int)CardPosition.FaceDownDefence;
            wanted.Sequence = 1;
            curse.Sequence = 2;
            bool blocked = lockMode == 2;
            var witch = bot.Hand.Last();
            bot.Hand.Remove(witch);
            witch.Location = CardLocation.Grave;
            bot.Graveyard.Add(witch);
            if (lockMode != 0)
                duel.Fields[1].MonsterZone[1] = Card(15291624, CardLocation.MonsterZone, 1);
            if (blocked)
                SetValley(false);
            var baronne = duel.Fields[1].MonsterZone[0] = Card(Baronne, CardLocation.MonsterZone, 1);
            Chain(baronne, 0);
            var target = threatened ? wanted : curse;
            duel.CurrentChainInfo.Last().Targets.Add(target);
            duel.ChainTargets.Add(target);
            duel.LastChainTargets.Add(target);
            duel.ChainTargetOnly.Add(target);
            Check(Accept(wanted, 0) == (threatened && !blocked), "save WANTED only when it is the target of removal");
            if (!threatened || blocked)
                continue;
            Chain(wanted, 0);
            duel.SolvingChainIndex = 2;
            Check(Select(HintMsg.AddToHand, 1, 1, witch).Single().Id == BlackWitch, "retrieve a live Black Witch");
            ai.OnChainSolved(2);
            Finish();
        }
    }

    private static void DragoonPayment()
    {
        foreach (int first in new[] { Vengeance, Witch, AshBlossomJoyousSpring })
        {
            Start(Dragoon);
            bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Dragoon));
            DrawHand(Witch, Vengeance, AshBlossomJoyousSpring, AshBlossomJoyousSpring);
            var cards = bot.Hand.OrderByDescending(c => c.Id == first).ToArray();
            const int Nibiru = 27204311;
            var nibiru = Card(Nibiru, CardLocation.Hand, 1);
            duel.Fields[1].Hand.Add(nibiru);
            Chain(nibiru, 0);
            Check(Accept(bot.MonsterZone[0], 1), "respond to Nibiru with Dragoon");
            Chain(bot.MonsterZone[0], 1);
            Check(duel.SolvingChainIndex == 0, "Dragoon discards before chain resolution");
            Check(Select(HintMsg.Discard, 1, 1, cards).Single().Id == AshBlossomJoyousSpring,
                "keep both engine pieces when a second Ash is offered");
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
            Finish(true);
        }
    }

    private static void ExpirePriorPrediction()
    {
        Start();
        DrawHand(Wanted, AshBlossomJoyousSpring);
        var wanted = bot.Hand[0];
        var main = Idle();
        OfferActivation(main, wanted, Wanted * 16);
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate && Predicts(BlackWitch, false),
            "first packet predicts a Black Witch search");
        bot.Hand.Remove(wanted);
        wanted.Location = CardLocation.SpellZone;
        Chain(bot.SpellZone[0] = wanted, 0);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(BlackWitch, CardLocation.Deck),
            Card(Vengeance, CardLocation.Deck)).Single().Id == BlackWitch, "fulfil the prediction");
        Finish();
        bot.SpellZone[0] = null;
        wanted.Location = CardLocation.Grave;
        bot.Graveyard.Add(wanted);
        bot.Hand.Clear();
        DrawHand(AshBlossomJoyousSpring, BlackWitch, Wanted);
        bot.Hand.RemoveAt(2);
        var witch = bot.Hand[1];
        main = Idle();
        witch.ActionIndex[1] = 0;
        main.SpecialSummonableCards.Add(witch);
        var slots = (System.Threading.SemaphoreSlim)typeof(WhiteForestAzaminaExecutor).GetField("AzaminaSlots",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        int held = 0;
        try
        {
            while (slots.Wait(0))
                held++;
            Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon,
                "fall back to the offered Witch after admission timeout");
            Check(!Predicts(BlackWitch, false) && PlannerCounter("_divergences") == 0,
                "retire a fulfilled forecast even if the second packet timed out");
        }
        finally
        {
            if (held > 0)
                slots.Release(held);
        }
    }


    private static void QueenTriggers(bool reverse)
    {
        var queen = bot.MonsterZone[0];
        var material = bot.Graveyard.Single(c => c.Id == AzaminaElzette);
        var offers = reverse ? new[] { material, queen } : new[] { queen, material };
        var descriptions = offers.Select(c => c == material ? AzaminaElzette * 16 + 2 : 0).ToArray();
        int first = ai.OnSelectChain(offers, descriptions, new[] { false, false });
        Check(first == Array.IndexOf(offers, material), "put Azamina Elzette below Queen to protect the Deck search");
        Chain(material, 2);
        Check(ai.OnSelectChain(new[] { queen }, new[] { 0 }, new[] { false }) == 0,
            "accept Queen's recovery on link two");
        Chain(queen, -Diabell * 16);
        var tales = bot.Graveyard.Single(c => c.Id == Tales);
        var targets = bot.Graveyard.Where(c => c.IsSpell() || c.IsTrap()).ToArray();
        Check(Select(HintMsg.AddToHand, 1, 1, targets).Single() == tales, "target Tales at Queen's activation");
        duel.CurrentChainInfo.Last().Targets.Add(tales);
    }

    private static void SimultaneousTriggers()
    {
        foreach (bool reverse in new[] { false, true })
        {
            foreach (bool magician in new[] { false, true })
            {
                Start(Diabell);
                bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Diabell));
                DrawHand(magician ? Diabellze : Witch, AshBlossomJoyousSpring, AshBlossomJoyousSpring,
                    magician ? CalledByTheGrave : AshBlossomJoyousSpring);
                bot.Graveyard.Add(Card(InfiniteImpermanence, CardLocation.Grave));
                bot.Graveyard.Add(Card(Tales, CardLocation.Grave));
                bot.Graveyard.Add(Card(AzaminaElzette, CardLocation.Grave));
                QueenTriggers(reverse);
                duel.SolvingChainIndex = 2;
                var tales = duel.GetCurrentSolvingChainInfo().Targets.Single();
                bot.Graveyard.Remove(tales);
                tales.Location = CardLocation.Hand;
                bot.Hand.Add(tales);
                ai.OnChainSolved(2);
                duel.SolvingChainIndex = 1;
                var result = Select(HintMsg.AddToHand, 1, 1, Card(Morrian, CardLocation.Deck),
                    Card(Deception, CardLocation.Deck), Card(Wanted, CardLocation.Deck)).Single();
                Check(result.Id == (magician ? Wanted : Deception),
                    "resolve Elzette after recovering Tales on the Magician and Deception routes");
                Finish();
                Check(!ai.HaveSelectedCards(), "the two searches leave no queued targets");
            }

            Start(Rciela);
            DrawHand(InfiniteImpermanence, AshBlossomJoyousSpring, AshBlossomJoyousSpring, AshBlossomJoyousSpring);
            var rciela = bot.MonsterZone[0];
            var material = Card(AzaminaElzette, CardLocation.Grave);
            bot.Graveyard.Add(material);
            var offers = reverse ? new[] { material, rciela } : new[] { rciela, material };
            int first = ai.OnSelectChain(offers, offers.Select(c => c.Id * 16 + (c == material ? 2 : 0)).ToArray(),
                new[] { false, false });
            Check(first == Array.IndexOf(offers, rciela), "Rciela still pays before Azamina Elzette");
        }
    }

    private static void QueenOnFive(int fourth, int fifth, int reward, bool spendWanted = false)
    {
        Start();
        // Reserve the opener followed by the four searches from the stock list.
        DrawHand(Elzette, InfiniteImpermanence, AshBlossomJoyousSpring, fourth, fifth,
            Silvy, Tales, AzaminaElzette, reward);
        var imperm = bot.Hand[1];
        var tales = bot.Hand[6];
        if (spendWanted)
        {
            var wanted = bot.Hand.Single(c => c.Id == Wanted);
            bot.Hand.Remove(wanted);
            wanted.Location = CardLocation.SpellZone;
            Chain(bot.SpellZone[0] = wanted, 0);
            Chain(Card(AshBlossomJoyousSpring, CardLocation.Grave, 1), -AshBlossomJoyousSpring * 16);
            duel.SolvingChainIndex = 2;
            ai.OnChainSolved(2);
            Finish(true);
            bot.SpellZone[0] = null;
            wanted.Location = CardLocation.Grave;
            bot.Graveyard.Add(wanted);
        }
        foreach (var paid in new[] { imperm, tales })
        {
            bot.Hand.Remove(paid);
            paid.Location = CardLocation.Grave;
            bot.Graveyard.Add(paid);
        }
        // Replay the five field entries and material exits. Tales already reset once for Rciela.
        foreach (int id in new[] { Elzette, Silvy, Rciela, AzaminaElzette, Diabell })
        {
            bool synchro = id == Rciela || id == Diabell;
            if (synchro)
            {
                for (int zone = 0; zone < 2; zone++)
                {
                    var material = bot.MonsterZone[zone];
                    bot.MonsterZone[zone] = null;
                    material.Location = CardLocation.Grave;
                    bot.Graveyard.Add(material);
                    ai.OnMove(material, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
                }
            }
            var source = synchro ? bot.ExtraDeck : bot.Hand;
            var card = source.First(c => c.Id == id);
            source.Remove(card);
            var from = card.Location;
            card.Location = CardLocation.MonsterZone;
            card.Sequence = bot.MonsterZone[0] == null ? 0 : 1;
            bot.MonsterZone[card.Sequence] = card;
            ai.OnMove(card, 0, (int)from, 0, (int)CardLocation.MonsterZone);
            if (id == Rciela)
            {
                Chain(card, 0);
                Finish();
                Chain(tales, -Tales * 16);
                Finish();
            }
        }
        Check(PlannerCounter("_summons") == 5 && bot.HasInGraveyard(Rciela), "Queen is summon five with Rciela spent");
        QueenTriggers(reward == Witch);
        Chain(Card(27204311, CardLocation.Hand, 1), 0);
    }

    private static void QueenIntoNibiru()
    {
        foreach (int keep in new[] { CalledByTheGrave, Witch, Wanted, Tales })
        {
            QueenOnFive(AshBlossomJoyousSpring, keep == Witch ? AshBlossomJoyousSpring : keep,
                keep == Witch ? Witch : Diabellze);
            Check(!Accept(bot.MonsterZone[0], 1) && bot.HasInHand(keep) && !ai.HaveSelectedCards(),
                "preserve " + keep + " when Queen would replay Rciela into Nibiru");
        }

        foreach (int renewable in new[] { Woes, Spoils, Curse })
        {
            QueenOnFive(renewable == Woes ? Morrian : CalledByTheGrave, renewable, Diabellze);
            var queen = bot.MonsterZone[0];
            Check(Accept(queen, 1), "Queen can still unlock a live graveyard trigger " + renewable);
            Chain(queen, 1);
            var offers = bot.Hand.Where(c => c.IsSpell() || c.IsTrap()).ToArray();
            Check(Select(HintMsg.ToGrave, 1, 1, offers).Single().Id == renewable && !ai.HaveSelectedCards(),
                "pay the renewable card before committing the tuner");
        }
    }

    private static void RecoverAfterNibiru(int reward, int unavailable = 0, bool spendWanted = false, bool shuffle = false)
    {
        int fifth = reward == Witch ? AshBlossomJoyousSpring : CalledByTheGrave;
        if (unavailable == Tales || unavailable == BlackWitch)
            fifth = unavailable;
        QueenOnFive(AshBlossomJoyousSpring, spendWanted ? Wanted : fifth, reward, spendWanted);
        if (unavailable == Magician || unavailable == Dragoon)
            bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == unavailable));
        var tales = duel.CurrentChainInfo[1].Targets.Single();
        if (unavailable == Tales)
        {
            // Losing the targeted copy to D.D. Crow leaves an unrelated Tales in hand.
            Chain(Card(24508238, CardLocation.Grave, 1), 0);
            duel.CurrentChainInfo.Last().Targets.Add(tales);
            duel.SolvingChainIndex = 4;
            bot.Graveyard.Remove(tales);
            tales.Location = CardLocation.Removed;
            bot.Banished.Add(tales);
            ai.OnChainSolved(4);
        }
        duel.SolvingChainIndex = 3;
        var queen = bot.MonsterZone[0];
        queen.Location = CardLocation.Grave;
        bot.Graveyard.Add(queen);
        bot.MonsterZone[0] = Card(27204312, CardLocation.MonsterZone);
        var nibiru = duel.CurrentChainInfo[2].RelatedCard;
        nibiru.Location = CardLocation.MonsterZone;
        duel.Fields[1].MonsterZone[0] = nibiru;
        ai.OnChainSolved(3);
        duel.SolvingChainIndex = 2;
        if (bot.Graveyard.Remove(tales))
        {
            tales.Location = CardLocation.Hand;
            bot.Hand.Add(tales);
            ai.OnMove(tales, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Hand);
            if (shuffle)
            {
                // OnShuffleHand reuses the slots and assigns new IDs. The two native hands
                // showed Tales in slots 2 and 1, away from the newly appended slot 4.
                var previous = bot.Hand[reward == Witch ? 1 : 2];
                tales.SetId(previous.RawId);
                previous.SetId(Tales);
                Check(tales.Id != Tales && bot.HasInHand(Tales), "the recovery survives a hand slot reassignment");
            }
        }
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        var options = new List<ClientCard> { Card(Deception, CardLocation.Deck), Card(Morrian, CardLocation.Deck) };
        if (unavailable != Wanted)
            options.Add(Card(Wanted, CardLocation.Deck));
        if (reward == Witch)
            options.Reverse();
        var search = Select(HintMsg.AddToHand, 1, 1, options.ToArray()).Single();
        bool recover = unavailable == 0 && !spendWanted;
        Check(search.Id == (recover ? Wanted : Deception),
            "rebuild with WANTED after the fifth summon tribute only with a live route, unavailable "
            + unavailable + ", WANTED already used " + spendWanted + ", shuffled " + shuffle);
        Finish();
        if (!recover)
            return;

        search.Location = CardLocation.Hand;
        bot.Hand.Add(search);
        Check(Accept(search, 0), "take the recovered WANTED search");
        bot.Hand.Remove(search);
        search.Location = CardLocation.SpellZone;
        Chain(bot.SpellZone[0] = search, 0);
        duel.SolvingChainIndex = 1;
        var witch = Select(HintMsg.AddToHand, 1, 1, Card(Vengeance, CardLocation.Deck),
            Card(BlackWitch, CardLocation.Deck)).Single();
        Check(witch.Id == BlackWitch && bot.HasInHand(Tales), "keep the returned Tales through the WANTED search");
        witch.Location = CardLocation.Hand;
        bot.Hand.Add(witch);
        Finish();
        bot.SpellZone[0] = null;
        search.Location = CardLocation.Grave;
        bot.Graveyard.Add(search);
        var main = Idle();
        main.SpecialSummonableCards.Add(witch);
        Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon, "summon Black Witch after Nibiru");
        var payment = Select(HintMsg.ToGrave, 1, 1, bot.Hand.Where(c => c != witch).ToArray()).Single();
        Check(payment.IsCode(AshBlossomJoyousSpring, Tales) && !ai.HaveSelectedCards(),
            "pay with spare Ash or Tales and retain the other starter");
    }

    private static void GazeAfterNibiru()
    {
        foreach (bool negated in new[] { false, true })
        {
            // Silvy and Azamina Elzette, Black Witch into Magician, then Hallowed for Mu.
            Start(Silvy, AzaminaElzette, Mu);
            duel.Turn = 2;
            DrawHand(Gaze, InfiniteImpermanence, AshBlossomJoyousSpring, AshBlossomJoyousSpring);
            var gaze = bot.Hand[0];
            var magician = bot.ExtraDeck.Single(c => c.Id == Magician);
            bot.ExtraDeck.Remove(magician);
            bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Mu));
            magician.Location = CardLocation.Grave;
            bot.Graveyard.Add(magician);
            bot.Banished.Add(Card(BlackWitch, CardLocation.Removed));
            foreach (int id in new[] { Tales, Wanted, AshBlossomJoyousSpring, Deception, Hallowed })
                bot.Graveyard.Add(Card(id, CardLocation.Grave));
            var enemy = duel.Fields[1];
            var unknown = enemy.SpellZone[0] = Card(0, CardLocation.SpellZone, 1);
            unknown.Position = (int)CardPosition.FaceDownDefence;
            var nibiru = Card(27204311, CardLocation.Hand, 1);
            Chain(bot.MonsterZone[2], 0);
            Chain(nibiru, 0);
            if (negated)
            {
                // Isolate the protocol flag independently of the host's response timing.
                duel.NegatedChainIndexList.Add(2);
                Check(Accept(gaze, 0), "a known negated Nibiru cannot threaten Dragoon");
                continue;
            }
            Check(!Accept(gaze, 0) && !ai.HaveSelectedCards(), "hold Gaze until Nibiru has finished tributing");
            Chain(Card(MaxxC, CardLocation.Grave, 1), 0);
            Check(!Accept(gaze, 0) && !ai.HaveSelectedCards(), "an intervening link leaves Nibiru pending");
            duel.SolvingChainIndex = 3;
            ai.OnChainSolved(3);
            duel.SolvingChainIndex = 2;
            for (int zone = 0; zone < 3; zone++)
            {
                var body = bot.MonsterZone[zone];
                body.Location = CardLocation.Grave;
                bot.Graveyard.Add(body);
                bot.MonsterZone[zone] = null;
            }
            nibiru.Location = CardLocation.MonsterZone;
            enemy.MonsterZone[0] = nibiru;
            bot.MonsterZone[0] = Card(27204312, CardLocation.MonsterZone);
            ai.OnChainSolved(2);
            duel.SolvingChainIndex = 1;
            var reward = Select(HintMsg.AddToHand, 1, 1, Card(Morrian, CardLocation.Deck)).Single();
            reward.Location = CardLocation.Hand;
            bot.Hand.Add(reward);
            Finish();
            Check(Accept(gaze, 0), "Gaze is available again immediately after Nibiru resolves");
            bot.Hand.Remove(gaze);
            gaze.Location = CardLocation.SpellZone;
            Chain(bot.SpellZone[0] = gaze, 0);
            Check(Select(HintMsg.ToDeck, 1, 1, magician).Single() == magician,
                "target the surviving Magician at activation");
            duel.SolvingChainIndex = 1;
            var dragoon = bot.ExtraDeck.Single(c => c.Id == Dragoon);
            Check(Select(HintMsg.SpSummon, 1, 1, dragoon).Single() == dragoon && !ai.HaveSelectedCards(),
                "select the stock Dragoon after the tribute window");
            Finish();
        }
    }

    private static void SpoilsAfterNibiru()
    {
        // Elzette, Imperm, WANTED, Spoils and Azamina Elzette. Silvy finds Tales.
        // Rciela pays Tales to find Rucia. Black Witch sends the reset Tales and is banished for Magician.
        Start(Rciela, Magician);
        DrawHand(Spoils, AzaminaElzette, Rucia);
        var spoils = bot.Hand[0];
        var illusion = bot.Hand[1];
        var caster = bot.Hand[2];
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Rciela));
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Magician));
        foreach (int id in new[] { InfiniteImpermanence, Elzette, Silvy, Wanted, Tales })
            bot.Graveyard.Add(Card(id, CardLocation.Grave));
        bot.Banished.Add(Card(BlackWitch, CardLocation.Removed));
        Chain(bot.MonsterZone[0], 0);
        Finish();
        Chain(bot.MonsterZone[1], 0);
        var nibiru = Card(27204311, CardLocation.Hand, 1);
        Chain(nibiru, 0);
        Check(!Accept(spoils, 0) && !ai.HaveSelectedCards(), "save both Spoils materials through Nibiru");
        duel.SolvingChainIndex = 2;
        for (int zone = 0; zone < 2; zone++)
        {
            var body = bot.MonsterZone[zone];
            body.Location = CardLocation.Grave;
            bot.Graveyard.Add(body);
            bot.MonsterZone[zone] = null;
        }
        nibiru.Location = CardLocation.MonsterZone;
        duel.Fields[1].MonsterZone[0] = nibiru;
        bot.MonsterZone[0] = Card(27204312, CardLocation.MonsterZone);
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        var gaze = Select(HintMsg.AddToHand, 1, 1, Card(Gaze, CardLocation.Deck)).Single();
        gaze.Location = CardLocation.Hand;
        bot.Hand.Add(gaze);
        Finish();

        // The Token alone cannot meet Spoils' race condition. Restore a legal body first.
        Chain(illusion, 0);
        duel.SolvingChainIndex = 1;
        var summon = Select(HintMsg.SpSummon, 1, 1, illusion, caster).Single();
        bot.Hand.Remove(summon);
        summon.Location = CardLocation.MonsterZone;
        summon.Sequence = 1;
        bot.MonsterZone[1] = summon;
        Finish();
        Check(Accept(spoils, 0), "take the live Spoils offer after Azamina Elzette resolves");
        bot.Hand.Remove(spoils);
        spoils.Location = CardLocation.SpellZone;
        Chain(bot.SpellZone[0] = spoils, 0);
        Check(ai.OnSelectOption(new[] { Spoils * 16 + 2, Spoils * 16 + 3 }) == 1, "choose the Fusion mode");
        duel.SolvingChainIndex = 1;
        var ilia = bot.ExtraDeck.First(c => c.Id == Ilia);
        Check(Select(HintMsg.SpSummon, 1, 1, bot.ExtraDeck.Single(c => c.Id == Mu), ilia).Single() == ilia,
            "summon Ilia after the tribute");
        var pair = Select(HintMsg.FusionMaterial, 2, 2, caster, illusion);
        Check(pair.Contains(illusion) && pair.Contains(caster) && !ai.HaveSelectedCards(),
            "preserve the Illusion and LIGHT Spellcaster for this Fusion");
        Finish();

        Start();
        DrawHand(Elzette, Spoils);
        Chain(bot.Hand[0], 0);
        spoils = bot.Hand[1];
        bot.Hand.Remove(spoils);
        spoils.Location = CardLocation.Grave;
        bot.Graveyard.Add(spoils);
        Chain(Card(AshBlossomJoyousSpring, CardLocation.Grave, 1), -AshBlossomJoyousSpring * 16);
        duel.SolvingChainIndex = 2;
        ai.OnChainSolved(2);
        Finish(true);
        Check(Accept(spoils, 1), "reset Spoils after paying for a negated monster effect");
    }

    private static void EarlyNibiru()
    {
        Start(Diabell);
        var queen = bot.MonsterZone[0];
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Diabell));
        DrawHand(Witch, InfiniteImpermanence, AshBlossomJoyousSpring, AshBlossomJoyousSpring);
        var spell = bot.SpellZone[5] = bot.Hand[0];
        bot.Hand.Remove(spell);
        spell.Sequence = 5;
        spell.Location = CardLocation.SpellZone;
        var elzette = Card(AzaminaElzette, CardLocation.Grave);
        bot.Graveyard.Add(elzette);
        bot.Graveyard.Add(Card(Silvy, CardLocation.Grave));
        bot.Graveyard.Add(Card(Tales, CardLocation.Grave));
        Chain(queen, 0);
        Chain(elzette, 2);
        var nibiru = Card(27204311, CardLocation.Hand, 1);
        Chain(nibiru, 0);
        Check(Accept(queen, 1), "respond to Nibiru before Magician or Gaze is available");
        Chain(queen, 1);
        var cost = Select(HintMsg.ToGrave, 1, 1, spell).Single();
        Check(cost == spell, "pay with the offered field spell while the chain is pending");
        bot.SpellZone[5] = null;
        spell.Location = CardLocation.Grave;
        bot.Graveyard.Add(spell);
        duel.SolvingChainIndex = 4;
        var tuner = Select(HintMsg.SpSummon, 1, 1, bot.ExtraDeck.Where(c => c.IsCode(Rciela, Silvera)).ToArray()).Single();
        Check(tuner.Id == Rciela, "put Rciela in reach of Silvy before the tribute");
        ai.OnChainSolved(4);
        bot.ExtraDeck.Remove(tuner);
        bot.MonsterZone[0] = null;
        queen.Location = tuner.Location = CardLocation.Grave;
        bot.Graveyard.Add(queen);
        bot.Graveyard.Add(tuner);
        duel.SolvingChainIndex = 3;
        duel.Fields[1].MonsterZone[0] = Card(27204311, CardLocation.MonsterZone, 1);
        bot.MonsterZone[0] = Card(27204312, CardLocation.MonsterZone);
        ai.OnChainSolved(3);
        duel.SolvingChainIndex = 2;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Morrian, CardLocation.Deck),
            Card(Deception, CardLocation.Deck)).Single().Id == Deception,
            "rebuild with Deception after Nibiru, despite the later Queen link");
        ai.OnChainSolved(2);
        Finish();
        Check(!ai.HaveSelectedCards(), "the interrupted Queen chain leaves no pending picks");
    }

    private static ClientCard WantedOrImperm(ClientCard wanted, ClientCard imperm, bool reverse)
    {
        var main = Idle(true);
        if (wanted != null && !reverse)
            OfferActivation(main, wanted, Wanted * 16);
        OfferActivation(main, imperm, 0);
        if (wanted != null && reverse)
            OfferActivation(main, wanted, Wanted * 16);
        var action = ai.OnSelectIdleCmd(main);
        return action.Action == MainPhaseAction.MainAction.Activate ? main.ActivableCards[action.Index] : null;
    }

    private static void ProtectWanted()
    {
        foreach (bool reverse in new[] { false, true })
        {
            Start();
            duel.Turn = 2;
            DrawHand(Wanted, InfiniteImpermanence, AshBlossomJoyousSpring, AshBlossomJoyousSpring,
                AshBlossomJoyousSpring, InfiniteImpermanence);
            var wanted = bot.Hand[0];
            var imperm = bot.Hand[1];
            var spare = bot.Hand[5];
            var enemy = duel.Fields[1];
            var abyss = enemy.MonsterZone[0] = Card(Abyss, CardLocation.MonsterZone, 1);
            var pater = enemy.MonsterZone[1] = Card(DisPater, CardLocation.MonsterZone, 1);
            pater.Sequence = 1;
            enemy.Banished.Add(Card(0, CardLocation.Removed, 1));
            Check(WantedOrImperm(wanted, imperm, reverse) == imperm,
                "protect the sole WANTED starter before Abyss can negate its search");
            bot.Hand.Remove(imperm);
            imperm.Location = CardLocation.SpellZone;
            imperm.Sequence = 0;
            bot.SpellZone[0] = imperm;
            ai.OnChaining(imperm, 0);
            duel.CurrentChain.Add(imperm);
            duel.CurrentChainInfo.Add(new ChainInfo(imperm, 0, 0));
            duel.LastChainPlayer = 0;
            var targets = reverse ? new[] { abyss, pater } : new[] { pater, abyss };
            Check(Select(HintMsg.Disable, 1, 1, targets).Single() == abyss && !ai.HaveSelectedCards(),
                "choose Abyss before Dis Pater and consume the Imperm selection");
            duel.CurrentChainInfo.Last().Targets.Add(abyss);
            if (reverse)
            {
                Chain(abyss, 0);
                duel.CurrentChainInfo.Last().Targets.Add(imperm);
                duel.SolvingChainIndex = 2;
                ai.OnChainSolved(2);
            }
            else
                enemy.MonsterZone[0] = Card(Abyss, CardLocation.MonsterZone, 1, true);
            Finish(reverse);
            bot.SpellZone[0] = null;
            imperm.Location = CardLocation.Grave;
            bot.Graveyard.Add(imperm);
            Check(WantedOrImperm(wanted, spare, !reverse) == wanted && !ai.HaveSelectedCards(),
                "keep the second Imperm once Abyss is disabled or has answered the first");
            bot.Hand.Remove(wanted);
            wanted.Location = CardLocation.SpellZone;
            Chain(bot.SpellZone[0] = wanted, 0);
            duel.SolvingChainIndex = 1;
            Check(Select(HintMsg.AddToHand, 1, 1, Card(Vengeance, CardLocation.Deck),
                Card(BlackWitch, CardLocation.Deck)).Single().Id == BlackWitch, "resolve the protected Black Witch search");
            Finish();
        }

        Start();
        duel.Turn = 2;
        DrawHand(Wanted, InfiniteImpermanence, AshBlossomJoyousSpring, AshBlossomJoyousSpring,
            AshBlossomJoyousSpring, CalledByTheGrave);
        duel.Fields[1].MonsterZone[0] = Card(DisPater, CardLocation.MonsterZone, 1);
        Check(WantedOrImperm(bot.Hand[0], bot.Hand[1], false) == bot.Hand[0],
            "WANTED goes first against Dis Pater without banished cards");
        duel.Fields[1].MonsterZone[0] = Card(Abyss, CardLocation.MonsterZone, 1);
        Check(WantedOrImperm(null, bot.Hand[1], false) == null && !ai.HaveSelectedCards(),
            "do not spend Imperm for an unoffered WANTED");
    }

    private static void FreeChainWanted()
    {
        // Draw Phase packet with WANTED, both Called by the Grave copies and the drawn Imperm.
        foreach (bool reverse in new[] { false, true })
        foreach (bool activeAbyss in new[] { false, true })
        {
            Start();
            duel.Turn = 2;
            DrawHand(Wanted, CalledByTheGrave, CalledByTheGrave, Gaze, Curse, InfiniteImpermanence);
            var enemy = duel.Fields[1];
            var pater = enemy.MonsterZone[0] = Card(DisPater, CardLocation.MonsterZone, 1);
            enemy.Graveyard.Add(Card(13764881, CardLocation.Grave, 1)); // Chain Resonator
            var wanted = bot.Hand[0];
            var imperm = bot.Hand[5];
            var offers = new[] { wanted, bot.Hand[1], bot.Hand[2], imperm };
            if (reverse)
                Array.Reverse(offers);
            var descs = offers.Select(c => c == wanted ? Wanted * 16 : 0).ToArray();
            duel.Phase = DuelPhase.Draw;
            ai.OnNewTurn();
            ai.OnNewPhase();
            if (!activeAbyss)
            {
                Check(ai.OnSelectChain(offers, descs, new bool[4], 0x210000) == Array.IndexOf(offers, wanted),
                    "take the free WANTED search against Dis Pater alone");
                continue;
            }

            var abyss = enemy.MonsterZone[1] = Card(Abyss, CardLocation.MonsterZone, 1);
            abyss.Sequence = 1;
            foreach (var phase in new[] { DuelPhase.Draw, DuelPhase.Standby, DuelPhase.Main1 })
            {
                duel.Phase = phase;
                ai.OnNewPhase();
                Check(ai.OnSelectChain(offers, descs, new bool[4], phase == DuelPhase.Draw ? 0x210000 : 0) == -1,
                    "defer WANTED until Imperm can cover Abyss in Main Phase, " + phase);
                Check(!Accept(wanted, 0) && !ai.HaveSelectedCards(), "a WANTED-only offer leaves no stale target");
            }
            Check(WantedOrImperm(wanted, imperm, reverse) == imperm,
                "use the first idle command to draw out Abyss");
            Check(Select(HintMsg.Disable, 1, 1, pater, abyss).Single() == abyss && !ai.HaveSelectedCards(),
                "waiting for idle preserves the exact Imperm target");
        }

        foreach (bool haveImperm in new[] { false, true })
        {
            Start();
            duel.Turn = 2;
            duel.Phase = DuelPhase.Draw;
            ai.OnNewTurn();
            ai.OnNewPhase();
            DrawHand(Wanted, CalledByTheGrave, CalledByTheGrave, Gaze, Curse,
                haveImperm ? InfiniteImpermanence : AshBlossomJoyousSpring);
            duel.Fields[1].MonsterZone[0] = Card(Abyss, CardLocation.MonsterZone, 1, haveImperm);
            Check(Accept(bot.Hand[0], 0), "take WANTED with no Imperm or a disabled Abyss");
        }
    }

    private static void BlackWitchWindow(int threat, bool protect, int banishedBy = -1, bool searched = false,
        int spare = AshBlossomJoyousSpring, bool offered = true, bool magician = true, bool withQuetz = false)
    {
        Start();
        duel.Turn = 2;
        var known = new List<int> { BlackWitch, InfiniteImpermanence };
        if (spare != 0)
            known.Add(spare);
        if (spare == Gaze)
            known.Add(AshBlossomJoyousSpring);
        if (searched)
            known.Add(Wanted);
        DrawHand(known.ToArray());
        var witch = bot.Hand[0];
        var imperm = bot.Hand[1];
        var blocker = duel.Fields[1].MonsterZone[0] = Card(threat, CardLocation.MonsterZone, 1);
        if (withQuetz)
        {
            var quetz = duel.Fields[1].MonsterZone[1] = Card(29053657, CardLocation.MonsterZone, 1);
            quetz.Sequence = 1;
        }
        if (banishedBy >= 0)
            duel.Fields[banishedBy].Banished.Add(Card(banishedBy == 0 ? Tales : 0, CardLocation.Removed, banishedBy));
        if (!magician)
            bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Magician));
        if (searched)
        {
            // WANTED has already resolved, so the alternative Magician procedure can banish Witch.
            var wanted = bot.Hand.Last();
            bot.Hand.Remove(wanted);
            wanted.Location = CardLocation.SpellZone;
            Chain(bot.SpellZone[0] = wanted, 0);
            Finish();
            bot.SpellZone[0] = null;
            wanted.Location = CardLocation.Grave;
            bot.Graveyard.Add(wanted);
        }
        var main = Idle(true);
        if (offered)
            main.SpecialSummonableCards.Add(witch);
        OfferActivation(main, imperm, 0);
        var pick = ai.OnSelectIdleCmd(main);
        Check((pick.Action == MainPhaseAction.MainAction.Activate) == protect,
            "hand Imperm before Black Witch, threat " + threat + ", banished by " + banishedBy
            + ", searched " + searched + ", spare " + spare + ", offered " + offered + ", Magician " + magician);
        if (!offered)
        {
            Check(!ai.HaveSelectedCards(), "an absent Witch offer cannot queue an Imperm target");
            return;
        }
        if (protect)
        {
            var targets = duel.Fields[1].GetFaceupMonsters().AsEnumerable().Reverse().ToArray();
            Check(Select(HintMsg.Disable, 1, 1, targets).Single() == blocker && !ai.HaveSelectedCards(),
                "Imperm covers the threat to Black Witch or Magician");
            bot.Hand.Remove(imperm);
            imperm.Location = CardLocation.Grave;
            bot.Graveyard.Add(imperm);
            duel.Fields[1].MonsterZone[0] = Card(threat, CardLocation.MonsterZone, 1, true);
            main = Idle(true);
            main.SpecialSummonableCards.Add(witch);
            pick = ai.OnSelectIdleCmd(main);
        }
        Check(pick.Action == MainPhaseAction.MainAction.SpSummon, "take the live Black Witch summon");
        var payment = Select(HintMsg.ToGrave, 1, 1, bot.Hand.Where(c => c != witch).ToArray()).Single();
        Check((spare != 0 || payment == imperm) && !ai.HaveSelectedCards(),
            "use an offered payment, including Imperm when it is the only one");
    }

    private static void CoverSilvy(ClientCard target, params ClientCard[] offers)
    {
        var main = Idle(true);
        OfferNormal(main, bot.Hand.Single(c => c.Id == Silvy));
        OfferActivation(main, bot.Hand.Single(c => c.Id == InfiniteImpermanence), 0);
        var action = ai.OnSelectIdleCmd(main);
        if (target == null)
            Check(action.Action == MainPhaseAction.MainAction.Summon, "keep Imperm for lack of a live negate");
        else
        {
            Check(action.Action == MainPhaseAction.MainAction.Activate, "protect Silvy against " + target.Name);
            Check(Select(HintMsg.Disable, 1, 1, offers).Single() == target,
                "prioritize the live negate on " + target.Name);
        }
        Check(!ai.HaveSelectedCards(), "the Silvy decision leaves no pending targets");
    }

    private static void QuetzalcoatlWindows()
    {
        const int effective = 29053656, printing = 29053657, king = 67809530, lubellion = 32731036;
        foreach (int id in new[] { printing, effective })
        foreach (int fuel in new[] { -1, 0, 1 })
        {
            Start();
            duel.Turn = 2;
            DrawHand(Silvy, InfiniteImpermanence);
            var enemy = duel.Fields[1];
            var quetz = enemy.MonsterZone[0] = Card(id, CardLocation.MonsterZone, 1);
            Check(quetz.Id == effective && quetz.RawId == id, "recognize both Quetzalcoatl printings");
            var pater = enemy.MonsterZone[1] = Card(DisPater, CardLocation.MonsterZone, 1);
            pater.Sequence = 1;
            if (fuel >= 0)
                duel.Fields[fuel].Banished.Add(Card(fuel == 0 ? Tales : 0, CardLocation.Removed, fuel));
            var targets = id == printing ? new[] { pater, quetz } : new[] { quetz, pater };
            CoverSilvy(fuel == 0 ? pater : quetz, targets);
        }

        foreach (int partner in new[] { 0, lubellion, Baronne, king, Abyss })
        {
            Start();
            duel.Turn = 2;
            DrawHand(Silvy, InfiniteImpermanence);
            var enemy = duel.Fields[1];
            var quetz = enemy.MonsterZone[0] = Card(printing, CardLocation.MonsterZone, 1);
            if (partner == 0)
            {
                CoverSilvy(null, quetz);
                continue;
            }
            var other = enemy.MonsterZone[1] = Card(partner, CardLocation.MonsterZone, 1, partner == king);
            other.Sequence = 1;
            // A disabled Dragon Synchro can still be returned. Neither a Warrior Synchro nor a plain Dragon can.
            if (partner == king)
                CoverSilvy(quetz, quetz);
            else
                CoverSilvy(partner == Abyss ? other : null, quetz, other);
        }

        Start();
        duel.Turn = 2;
        DrawHand(Wanted, InfiniteImpermanence);
        duel.Fields[1].MonsterZone[0] = Card(printing, CardLocation.MonsterZone, 1);
        var synchro = duel.Fields[1].MonsterZone[1] = Card(king, CardLocation.MonsterZone, 1);
        synchro.Sequence = 1;
        Check(WantedOrImperm(bot.Hand[0], bot.Hand[1], true) == bot.Hand[0],
            "WANTED can resolve before a monster-only negate");

        Start();
        duel.Turn = 2;
        DrawHand(Silvy, InfiniteImpermanence);
        var dragon = duel.Fields[1].MonsterZone[0] = Card(printing, CardLocation.MonsterZone, 1);
        Chain(dragon, 0);
        synchro = duel.Fields[1].MonsterZone[1] = Card(king, CardLocation.MonsterZone, 1);
        synchro.Sequence = 1;
        Finish();
        CoverSilvy(dragon, synchro, dragon);

        Start();
        duel.Turn = 2;
        DrawHand(Silvy, InfiniteImpermanence, AzaminaElzette);
        dragon = duel.Fields[1].MonsterZone[0] = Card(printing, CardLocation.MonsterZone, 1);
        synchro = duel.Fields[1].MonsterZone[1] = Card(king, CardLocation.MonsterZone, 1);
        synchro.Sequence = 1;
        var returned = duel.Fields[1].MonsterZone[2] = Card(DisPater, CardLocation.MonsterZone, 1);
        returned.Sequence = 2;
        Chain(bot.Hand[2], 0);
        Chain(dragon, 1);
        duel.SolvingChainIndex = 2;
        duel.Fields[1].MonsterZone[2] = null;
        returned.Location = CardLocation.Extra;
        ai.OnChainSolved(2);
        Finish(true);
        CoverSilvy(null, dragon, synchro);
        duel.Turn += 2;
        ai.OnNewTurn();
        ai.OnNewPhase();
        CoverSilvy(dragon, dragon, synchro);
    }

    private static void ElzettePayment(int target, int sixth, bool keep, bool reverse = false, bool offered = true)
    {
        Start();
        duel.Turn = 2;
        DrawHand(Elzette, InfiniteImpermanence, AshBlossomJoyousSpring, AshBlossomJoyousSpring,
            AshBlossomJoyousSpring, sixth);
        var elzette = bot.Hand[0];
        var imperm = bot.Hand[1];
        var blocker = duel.Fields[1].MonsterZone[0] = Card(target, CardLocation.MonsterZone, 1);
        if (target == DisPater)
            bot.Banished.Add(Card(Tales, CardLocation.Removed));
        var main = Idle(true);
        foreach (var monster in bot.Hand.Where(c => c.IsMonster() && c.Level <= 4))
            OfferNormal(main, monster);
        if (reverse)
            OfferActivation(main, imperm, 0);
        if (offered)
            OfferActivation(main, elzette, Elzette * 16);
        if (!reverse)
            OfferActivation(main, imperm, 0);
        var choice = ai.OnSelectIdleCmd(main);
        Check(choice.Action == MainPhaseAction.MainAction.Activate && main.ActivableCards[choice.Index] == (keep ? elzette : imperm),
            "reserve the only Elzette payment against field negates, target " + target + ", sixth " + sixth);
        if (!keep)
        {
            Check(Select(HintMsg.Disable, 1, 1, blocker).Single() == blocker && !ai.HaveSelectedCards(),
                "Imperm still answers a live threat when the sole-payment exception does not apply");
            return;
        }
        Chain(elzette, 0);
        Check(Select(HintMsg.ToGrave, 1, 1, imperm).Single() == imperm && !ai.HaveSelectedCards(),
            "send the hand trap for Elzette with no queued disable target");
        bot.Hand.Remove(imperm);
        imperm.Location = CardLocation.Grave;
        bot.Graveyard.Add(imperm);
        duel.SolvingChainIndex = 1;
        bot.Hand.Remove(elzette);
        elzette.Location = CardLocation.MonsterZone;
        bot.MonsterZone[0] = elzette;
        Check(Select(HintMsg.AddToHand, 1, 1, Card(Diabellze, CardLocation.Deck),
            Card(Silvy, CardLocation.Deck)).Single().Id == Silvy, "find the normal summon after the hand effect");
        Finish();
    }

    private static void ClearInterruption(int target, bool fuel, bool used)
    {
        Start();
        duel.Turn = 2;
        DrawHand(Silvy, InfiniteImpermanence);
        var enemy = duel.Fields[1];
        var blocker = enemy.MonsterZone[0] = Card(target, CardLocation.MonsterZone, 1);
        if (fuel)
            enemy.Banished.Add(Card(0, CardLocation.Removed, 1));
        if (used)
        {
            Chain(blocker, 0);
            Finish(true);
        }
        var main = Idle(true);
        OfferNormal(main, bot.Hand[0]);
        OfferActivation(main, bot.Hand[1], 0);
        var choice = ai.OnSelectIdleCmd(main);
        bool act = !used && (target == Abyss || fuel);
        Check((choice.Action == MainPhaseAction.MainAction.Activate) == act,
            "use hand Imperm before committing Silvy only against live disruption " + target);
        if (act)
        {
            Check(Select(HintMsg.Disable, 1, 1, blocker).Single() == blocker, "choose the offered disruption");
            Check(!ai.HaveSelectedCards(), "consume the Imperm target");
        }
        if (used)
        {
            duel.Turn += 2;
            ai.OnNewTurn();
            ai.OnNewPhase();
            main = Idle(true);
            OfferActivation(main, bot.Hand[1], 0);
            Check(ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate,
                "enemy disruption is available again on a new turn");
        }
    }

    public static int Main(string[] args)
    {
        try
        {
            NamedCardsManager.Init(args[0]);
            WitchLimits();
            DeceptionIntoHallowed();
            ResolveWanted();
            MagicianSetup();
            FusionMaterials();
            RedirectedPayments();
            ProtectSpoils();
            ConserveIlia();
            PreserveMorrian();
            PlanAndRecover();
            FiliaOptions();
            SetFilia();
            FiliaSource();
            SimultaneousTriggers();
            QueenIntoNibiru();
            RecoverAfterNibiru(Diabellze, shuffle: true);
            RecoverAfterNibiru(Witch, shuffle: true);
            RecoverAfterNibiru(Diabellze);
            RecoverAfterNibiru(Witch);
            foreach (int missing in new[] { Magician, Dragoon, BlackWitch, Tales, Wanted })
                RecoverAfterNibiru(Diabellze, missing);
            RecoverAfterNibiru(Diabellze, spendWanted: true);
            GazeAfterNibiru();
            SpoilsAfterNibiru();
            EarlyNibiru();
            DragoonPayment();
            TargetedWanted();
            ResolveSearchLock();
            GraveWanted();
            ExpirePriorPrediction();
            ProtectWanted();
            FreeChainWanted();
            BlackWitchWindow(Abyss, true);
            BlackWitchWindow(DisPater, true, banishedBy: 0);
            BlackWitchWindow(DisPater, true, banishedBy: 1);
            BlackWitchWindow(DisPater, true, searched: true);
            BlackWitchWindow(DisPater, false);
            BlackWitchWindow(DisPater, false, searched: true, spare: Gaze);
            BlackWitchWindow(DisPater, false, searched: true, magician: false);
            BlackWitchWindow(Abyss, false, spare: 0);
            BlackWitchWindow(Abyss, false, offered: false);
            BlackWitchWindow(DisPater, true, searched: true, withQuetz: true);
            QuetzalcoatlWindows();
            foreach (int target in new[] { Abyss, Phantasmal })
            {
                ElzettePayment(target, Rucia, true);
                ElzettePayment(target, Rucia, true, reverse: true);
                ElzettePayment(target, Silvy, false);
                ElzettePayment(target, CalledByTheGrave, false);
                ElzettePayment(target, Rucia, false, offered: false);
            }
            ElzettePayment(DisPater, Rucia, false);
            ClearInterruption(Abyss, false, false);
            ClearInterruption(Abyss, false, true);
            ClearInterruption(DisPater, false, false);
            ClearInterruption(DisPater, true, false);
            ClearInterruption(DisPater, true, true);
            Console.WriteLine("WhiteForestAzamina synthetic decisions and prompt checks passed: " + checkedCount);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
