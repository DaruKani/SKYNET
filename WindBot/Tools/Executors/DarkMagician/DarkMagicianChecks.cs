using System;
using System.Collections.Generic;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using Id = WindBot.Game.AI.Decks.DarkMagicianExecutor.CardId;
using Action = WindBot.Game.MainPhaseAction.MainAction;

// Synthetic dispatcher checks for openings and recovery. This fixture supplies
// intermediate observations explicitly and does not simulate Lua or an opponent.
internal sealed class DarkMagicianChecks
{
    private readonly Duel duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1 };
    private readonly GameAI ai;
    private readonly ClientField bot;
    private static int checks;

    private static void Check(bool success, string label)
    {
        if (!success)
            throw new InvalidOperationException(label);
        checks++;
    }

    private DarkMagicianChecks(Deck deck)
    {
        bot = duel.Fields[0];
        bot.Init(deck.Cards.Count, 0, 0);
        bot.SetInitialDeck(deck.Cards);
        foreach (var card in deck.ExtraCards)
            bot.ExtraDeck.Add(Card(card.Id, CardLocation.Extra));
        duel.Fields[1].Init(40, 0, 1);
        duel.Fields[1].LifePoints = bot.LifePoints = 8000;
        ai = new GameAI(new GameClient(new WindBotInfo { Deck = "DarkMagician", Dialog = "default", Chat = false }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        Check(ai.Executor.Deck == "AI_DarkMagician", "registration");
        ai.OnNewTurn();
        ai.OnNewPhase();
    }

    private static ClientCard Card(int id, CardLocation location = CardLocation.Deck, int player = 0)
    {
        var card = new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        if (card.Data != null)
            typeof(ClientCard).GetProperty("Attack").SetValue(card, card.Data.Attack, null);
        return card;
    }

    private ClientCard Extra(int id)
    {
        return bot.ExtraDeck.First(c => c.Id == id);
    }

    private void Chain(ClientCard card, int index = 0)
    {
        ai.OnChaining(card, card.Controller);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + index));
        duel.LastChainPlayer = card.Controller;
    }

    private void Finish(bool negated = false)
    {
        duel.SolvingChainIndex = 1;
        if (negated)
            duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(1);
        ai.OnChainEnd();
        duel.SolvingChainIndex = 0;
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.NegatedChainIndexList.Clear();
        duel.LastChainPlayer = -1;
    }

    private ClientCard Select(int hint, params ClientCard[] offered)
    {
        return ai.OnSelectCard(offered, 1, 1, hint, false).Single();
    }

    private Action Idle(ClientCard summon, ClientCard special, params ClientCard[] spells)
    {
        var main = new MainPhase { CanEndPhase = true };
        if (summon != null)
            main.SummonableCards.Add(summon);
        if (special != null)
            main.SpecialSummonableCards.Add(special);
        foreach (ClientCard card in spells)
        {
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(card);
            main.ActivableDescs.Add(card.Id * 16);
        }
        duel.MainPhase = main;
        return ai.OnSelectIdleCmd(main).Action;
    }

    private void Rod(ClientCard rod, int expected)
    {
        rod.Location = CardLocation.Hand;
        bot.Hand.Add(rod);
        Check(Idle(rod, null, Card(Id.WindwitchIceBell, CardLocation.Hand)) == Action.Summon, "Rod before WIND lock");
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        bot.Hand.Remove(rod);
        bot.MonsterZone[0] = rod;
        rod.Location = CardLocation.MonsterZone;
        Check(ai.OnSelectEffectYn(rod, rod.Id * 16), "accept Rod search");
        Chain(rod);
        duel.SolvingChainIndex = 1;
        var found = Select(HintMsg.AddToHand, Card(Id.DarkMagicalCircle), Card(Id.SoulServant), Card(Id.DarkMagicalCurtain));
        Check(found.Id == expected, "Rod search expected " + expected);
        Finish();
    }

    private void Opening(bool curtainFirst)
    {
        var rod = Card(Id.MagiciansRod);
        if (!curtainFirst)
            Rod(rod, Id.DarkMagicalCurtain);
        var curtain = Card(Id.DarkMagicalCurtain, CardLocation.Hand);
        bot.Hand.Add(curtain);
        Check(Idle(null, null, curtain) == Action.Activate, "activate Curtain");
        Chain(curtain);
        bot.Hand.Remove(curtain);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectYesNo(curtain.Id * 16 + 1), "accept Curtain summon");
        var dm = Card(Id.DarkMagician);
        Check(Select(HintMsg.SpSummon, Card(Id.DarkMagician, CardLocation.Hand), rod, dm) == dm, "Curtain summons Deck copy");
        dm.Location = CardLocation.MonsterZone;
        bot.MonsterZone[1] = dm;
        var gaze = Card(Id.GazeOfTimaeus);
        Check(ai.OnSelectYesNo(curtain.Id * 16 + 2), "accept Curtain search");
        Check(Select(HintMsg.AddToHand, Card(Id.SoulServant), gaze) == gaze, "Curtain finds Gaze");
        Finish();
        gaze.Location = CardLocation.Hand;
        bot.Hand.Add(gaze);
        Check(ai.OnSelectChain(new[] { gaze }, new[] { gaze.Id * 16 }, new[] { false }, 0) == -1, "hold free-chain Gaze");
        var destruction = Extra(Id.DarkMagicianOfDestruction);
        Check(Idle(null, destruction, gaze) == Action.SpSummon, "Destruction before Gaze");
        Check(Select(HintMsg.Remove, Card(Id.ApprenticeLllusionMagician, CardLocation.MonsterZone), dm) == dm, "banish DM");
        bot.ExtraDeck.Remove(destruction);
        destruction.Location = CardLocation.MonsterZone;
        typeof(ClientCard).GetProperty("Alias").SetValue(destruction, Id.DarkMagician, null);
        bot.MonsterZone[1] = destruction;
        Check(ai.OnSelectEffectYn(destruction, destruction.Id * 16), "accept Destruction search");
        Chain(destruction);
        duel.SolvingChainIndex = 1;
        var soul = Card(Id.SoulServant);
        Check(Select(HintMsg.AddToHand, Card(Id.EternalSoul), soul, Card(Id.MagiciansRod)).Id ==
            (curtainFirst ? Id.MagiciansRod : Id.SoulServant), "Destruction chooses missing starter");
        Finish();
        if (curtainFirst)
            Rod(rod, Id.SoulServant);
        soul.Location = CardLocation.Hand;
        bot.Hand.Add(soul);
        var ip = Extra(Id.Masquerena);
        if (curtainFirst)
            Link(ip, rod, destruction, soul, gaze);
        Check(Idle(null, curtainFirst ? null : ip, gaze, soul) == Action.Activate
            && ai.LastDecisionSource.EndsWith(".SoulServantEffect"), "Soul before Gaze");
        Chain(soul);
        duel.SolvingChainIndex = 1;
        var servant = Card(Id.PharaohsServant);
        Check(Select(soul.Id * 16 + 2, gaze, Card(Id.DarkMagicalCircle), servant) == servant, "stack Pharaoh's Servant");
        Finish();
        bot.Hand.Remove(soul);
        soul.Location = CardLocation.Grave;
        bot.Graveyard.Add(soul);
        Check(Idle(null, null, gaze, soul) == Action.Activate && ai.LastDecisionSource.EndsWith(".SoulServantEffect"), "draw before Gaze");
        Chain(soul, 1);
        bot.Graveyard.Remove(soul);
        Finish();
        servant.Location = CardLocation.Hand;
        bot.Hand.Add(servant);
        if (!curtainFirst)
            Link(ip, rod, destruction, servant, gaze);
        Check(Idle(null, null, gaze, servant) == Action.Activate && ai.LastDecisionSource.EndsWith(".PharaohsServantEffect"), "Servant opens chain");
        Chain(servant);
        Check(Select(HintMsg.Confirm, Card(Id.DarkMagicAttack, CardLocation.Hand), gaze) == gaze, "reveal Gaze");
        Check(ai.OnSelectChain(new[] { gaze }, new[] { gaze.Id * 16 }, new[] { false }, 0) == 0, "chain Gaze");
        Chain(gaze);
        Check(Select(HintMsg.ToDeck, Card(Id.DarkMagician, CardLocation.MonsterZone), destruction) == destruction, "use grave Destruction");
        duel.SolvingChainIndex = 2;
        Check(Select(HintMsg.SpSummon, Extra(Id.DarkMagicianTheDragonKnight), Extra(Id.RedEyesDarkDragoon)).Id == Id.RedEyesDarkDragoon, "first Dragoon");
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectYesNo(servant.Id * 16 + 2), "accept Servant set");
        Check(Select(HintMsg.Set, Card(Id.EternalSoul), Card(Id.GazeOfTimaeus)).Id == Id.GazeOfTimaeus, "earlier chain sets Gaze");
        Finish();
    }

    private void Link(ClientCard ip, ClientCard rod, ClientCard destruction, ClientCard spell, ClientCard gaze)
    {
        Check(Idle(null, ip, spell, gaze) == Action.SpSummon, "link at correct step");
        var spare = Card(Id.ApprenticeLllusionMagician, CardLocation.MonsterZone);
        Check(Select(HintMsg.LinkMaterial, spare, rod, destruction) == destruction, "link Destruction");
        Check(Select(HintMsg.LinkMaterial, spare, rod) == rod, "link Rod");
        ai.CleanSelectMaterials();
        bot.MonsterZone[0] = bot.MonsterZone[1] = null;
        bot.ExtraDeck.Remove(ip);
        ip.Location = CardLocation.MonsterZone;
        bot.MonsterZone[5] = ip;
        destruction.Location = rod.Location = CardLocation.Grave;
        bot.Graveyard.Add(destruction);
        bot.Graveyard.Add(rod);
    }

    private void Interruptions()
    {
        var rod = Card(Id.MagiciansRod, CardLocation.MonsterZone);
        bot.MonsterZone[0] = rod;
        Chain(rod);
        Finish(true);
        var gaze = Card(Id.GazeOfTimaeus, CardLocation.Hand);
        bot.Hand.Add(gaze);
        Check(Idle(null, Extra(Id.Masquerena), gaze) == Action.ToEndPhase, "no invented material after interrupted search");
        Check(Idle(null, null, Card(Id.DarkMagicalCurtain, CardLocation.Hand)) == Action.Activate, "fallback to hard-drawn Curtain");
        var droll = Card(Id.LockBird, CardLocation.Hand, 1);
        Chain(droll);
        Finish(true);
        Check(ai.OnSelectEffectYn(rod, -1), "negated Droll does not suppress Rod");
        Chain(droll);
        Finish();
        Check(!ai.OnSelectEffectYn(rod, -1), "resolved Droll suppresses Rod");
        var dm = Card(Id.DarkMagician, CardLocation.MonsterZone);
        bot.MonsterZone[1] = dm;
        Check(Idle(null, Extra(Id.DarkMagicianOfDestruction), gaze) == Action.Activate
            && ai.LastDecisionSource.EndsWith(".GazeEffect"), "fuse with Normal Monster under Droll");
        bot.MonsterZone[1] = null;
        Check(Idle(null, null, gaze) == Action.ToEndPhase, "lost material blocks Gaze");
        ai.OnNewTurn();
        ai.OnNewPhase();
        Check(ai.OnSelectEffectYn(rod, -1), "Droll expires");
        var soul = Card(Id.SoulServant, CardLocation.Grave);
        Chain(soul, 1);
        Finish(true);
        bot.MonsterZone[1] = dm;
        Check(Idle(null, null, Card(Id.SoulServant, CardLocation.Hand)) == Action.ToEndPhase, "negated draw still spent");
        ai.OnNewTurn();
        ai.OnNewPhase();
        Check(Idle(null, null, Card(Id.SoulServant, CardLocation.Hand)) == Action.Activate, "Soul draw resets");
        var first = Card(Id.EternalSoul);
        Check(Select(HintMsg.AddToHand, first, Card(Id.DarkMagicalCurtain)) == first, "rejections leave selections clean");
    }

    private void OpponentTurn()
    {
        duel.Player = 1;
        var ip = bot.MonsterZone[5] = Card(Id.Masquerena, CardLocation.MonsterZone);
        var dragoon = bot.MonsterZone[1] = Card(Id.RedEyesDarkDragoon, CardLocation.MonsterZone);
        var servant = bot.MonsterZone[2] = Card(Id.PharaohsServant, CardLocation.MonsterZone);
        typeof(ClientCard).GetProperty("Alias").SetValue(servant, Id.DarkMagician, null);
        var gaze = bot.SpellZone[0] = Card(Id.GazeOfTimaeus, CardLocation.SpellZone);
        var ash = Card(Id.AshBlossom, CardLocation.Hand);
        var discard = Card(Id.SoulServant, CardLocation.Hand);
        bot.Hand.Add(ash);
        bot.Hand.Add(discard);
        var enemy = duel.Fields[1].MonsterZone[0] = Card(Id.MagiciansRod, CardLocation.MonsterZone, 1);
        Check(!ai.OnSelectEffectYn(gaze, -1), "hold second Gaze for first negate");
        Check(!ai.OnSelectEffectYn(ip, -1), "preserve unspent Dragoon");
        Chain(ip);
        Check(!ai.OnSelectEffectYn(dragoon, dragoon.Id * 16 + 1), "never negate own link");
        Finish(true);
        Chain(enemy);
        Check(ai.OnSelectEffectYn(dragoon, dragoon.Id * 16 + 1), "negate enemy link");
        Chain(dragoon, 1);
        Check(Select(HintMsg.Discard, ash, discard) == discard, "save interruption in hand");
        Finish();
        Check(ai.OnSelectEffectYn(ip, -1), "I:P after Dragoon negate");
        Chain(ip);
        duel.SolvingChainIndex = 1;
        var sp = Extra(Id.LittleKnight);
        Check(Select(HintMsg.SpSummon, Extra(Id.ApprenticeWitchling), sp) == sp, "I:P into S:P");
        Check(Select(HintMsg.LinkMaterial, servant, dragoon) == dragoon, "spend used Dragoon");
        Finish();
        Check(ai.OnSelectEffectYn(gaze, -1), "second Gaze enabled");
        Chain(gaze);
        Check(Select(HintMsg.ToDeck, servant) == servant, "Servant becomes second Dragoon material");
        Finish();
        Chain(sp);
        Check(Select(HintMsg.Remove, servant, enemy) == enemy, "S:P banishes opposing card");
        Finish();
        Chain(enemy);
        Check(ai.OnSelectEffectYn(sp, sp.Id * 16 + 1), "S:P temporary banish");
        Chain(sp, 1);
        Check(Select(HintMsg.Remove, servant, sp) == sp, "S:P first target");
        Check(Select(HintMsg.Remove, servant, enemy) == enemy, "S:P second target");
        Finish();
    }

    private void Traps()
    {
        var strike = bot.SpellZone[0] = Card(Id.SolemnStrike, CardLocation.SpellZone);
        duel.LastSummonPlayer = 0;
        Check(!ai.OnSelectEffectYn(strike, -1), "Strike declines own summon");
        duel.LastSummonPlayer = 1;
        Check(ai.OnSelectEffectYn(strike, -1), "Strike accepts enemy summon outside chain");
        bot.LifePoints = 1500;
        Check(!ai.OnSelectEffectYn(strike, -1), "Strike holds at 1500");
        var rod = bot.MonsterZone[0] = Card(Id.MagiciansRod, CardLocation.MonsterZone);
        var servant = bot.MonsterZone[1] = Card(Id.PharaohsServant, CardLocation.MonsterZone);
        var illusion = Card(Id.LllusionMagic, CardLocation.Hand);
        Chain(rod);
        Chain(Card(10045474, CardLocation.SpellZone, 1));
        duel.ChainTargets.Add(rod);
        Check(ai.OnSelectEffectYn(illusion, -1), "Illusion Magic evades targeted negation");
        Chain(illusion);
        Check(Select(HintMsg.Release, servant, rod) == rod, "tribute targeted Rod");
        duel.SolvingChainIndex = 3;
        var a = Card(Id.DarkMagician);
        var b = Card(Id.DarkMagician);
        var two = ai.OnSelectCard(new[] { Card(Id.PharaohsServant, CardLocation.Grave), a, b },
            1, 2, HintMsg.AddToHand, false);
        Check(two.Count == 2 && two.Contains(a) && two.Contains(b), "two distinct Magicians");
        Finish();
        duel.ChainTargets.Clear();
        var nav = bot.SpellZone[1] = Card(Id.MagicianNavigation, CardLocation.SpellZone);
        nav.Position = (int)CardPosition.FaceDownDefence;
        var dm = Card(Id.DarkMagician, CardLocation.Hand);
        bot.Hand.Add(dm);
        Check(ai.OnSelectEffectYn(nav, -1), "Navigation deploys");
        Chain(nav);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.SpSummon, dm) == dm, "Navigation first from hand");
        Check(Select(HintMsg.SpSummon, Card(Id.DarkMagician), Card(Id.ApprenticeLllusionMagician)).Id ==
            Id.ApprenticeLllusionMagician, "Navigation second from Deck");
        Finish();
        var soul = bot.SpellZone[2] = Card(Id.EternalSoul, CardLocation.SpellZone);
        Chain(soul);
        int search = soul.Id * 16 + 2;
        int summon = soul.Id * 16 + 1;
        Check(ai.OnSelectOption(new[] { search, summon }) == 1, "Soul chooses summon by offered index");
        Check(ai.OnSelectOption(new[] { search }) == 0, "Soul search only");
        duel.SolvingChainIndex = 1;
        var knight = Card(Id.DarkMagicianTheDragonKnight, CardLocation.Grave);
        Check(Select(HintMsg.SpSummon, dm, knight) == knight, "revive Dragon Knight");
        Finish();
        var circle = bot.SpellZone[3] = Card(Id.DarkMagicalCircle, CardLocation.SpellZone);
        var opposing = duel.Fields[1].MonsterZone[0] = Card(Id.DarkMagician, CardLocation.MonsterZone, 1);
        Chain(circle);
        Check(Select(HintMsg.Remove, Card(0, CardLocation.SpellZone, 1), opposing) == opposing, "Circle banishes public threat");
        Finish();
        Check(!ai.HaveSelectedCards(), "trap prompts clear after chain");
    }

    private void Windwitch()
    {
        var ice = Card(Id.WindwitchIceBell, CardLocation.Hand);
        var glass = Card(Id.WindwitchGlassBell);
        var snow = Card(Id.WindwitchSnowBell);
        Check(Idle(null, null, ice) == Action.Activate, "fallback Ice Bell");
        Chain(ice);
        ice.Location = CardLocation.MonsterZone;
        bot.MonsterZone[0] = ice;
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.SpSummon, snow, glass) == glass, "Ice Bell chooses Glass");
        Finish();
        glass.Location = CardLocation.MonsterZone;
        bot.MonsterZone[1] = glass;
        Check(ai.OnSelectEffectYn(ice, ice.Id * 16 + 2) && !ai.HaveSelectedCards(), "burn queues no summon");
        Check(ai.OnSelectEffectYn(glass, glass.Id * 16), "Glass search");
        Chain(glass);
        duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, Card(Id.WindwitchIceBell), snow) == snow, "Glass searches Snow");
        Finish();
        snow.Location = CardLocation.Hand;
        Check(Idle(null, null, snow) == Action.Activate, "deploy Snow");
        snow.Location = CardLocation.MonsterZone;
        bot.MonsterZone[2] = snow;
        var winter = Extra(Id.WindwitchWinterBell);
        Check(Idle(null, winter) == Action.SpSummon, "summon Winter Bell");
        var pair = ai.OnSelectCard(new[] { snow, glass, ice }, 2, 2, HintMsg.SynchroMaterial, false);
        Check(pair.Contains(ice) && pair.Contains(glass), "reserve Snow for Crystal Wing");
        ai.CleanSelectMaterials();
        bot.MonsterZone[0] = winter;
        bot.MonsterZone[1] = null;
        winter.Location = CardLocation.MonsterZone;
        Check(Idle(null, Extra(Id.CrystalWingSynchroDragon)) == Action.SpSummon, "Crystal Wing offered");
        ai.CleanSelectMaterials();
        bot.MonsterZone[0] = ice;
        bot.MonsterZone[1] = glass;
        bot.MonsterZone[2] = null;
        Check(Idle(null, winter) == Action.ToEndPhase, "no Snow after lost search");
        Check(Idle(null, Extra(Id.ClearWingFastDragon)) == Action.SpSummon, "fallback Fast Dragon");
    }

    private void Recovery()
    {
        var destruction = bot.MonsterZone[0] = Card(Id.DarkMagicianOfDestruction, CardLocation.MonsterZone);
        typeof(ClientCard).GetProperty("Disabled").SetValue(destruction, 1, null);
        Check(!ai.OnSelectEffectYn(destruction, destruction.Id * 16), "decline disabled search");
        var rod = bot.MonsterZone[1] = Card(Id.MagiciansRod, CardLocation.MonsterZone);
        var gaze = Card(Id.GazeOfTimaeus, CardLocation.Hand);
        bot.Hand.Add(gaze);
        var ip = Extra(Id.Masquerena);
        Check(Idle(null, ip, gaze) == Action.SpSummon, "move disabled Destruction to grave via I:P");
        ai.CleanSelectMaterials();
        bot.MonsterZone[0] = bot.MonsterZone[1] = null;
        destruction.LastLocation = CardLocation.MonsterZone;
        destruction.Location = CardLocation.Grave;
        bot.Graveyard.Add(destruction);
        Check(Idle(null, null, gaze) == Action.Activate, "field-only disable no longer suppresses grave name");
        bot.Graveyard.Clear();
        Check(Idle(null, null, gaze) == Action.ToEndPhase, "respect grave removal");
        bot.Hand.Clear();
        bot.MonsterZone[0] = rod;
        bot.MonsterZone[1] = destruction;
        destruction.Location = CardLocation.MonsterZone;
        duel.Phase = DuelPhase.Main2;
        duel.Fields[1].MonsterZone[0] = Card(Id.DarkMagician, CardLocation.MonsterZone, 1);
        Check(Idle(null, Extra(Id.LittleKnight)) == Action.SpSummon, "direct S:P recovery after lost Gaze");
        ai.CleanSelectMaterials();
        var normal = bot.MonsterZone[0] = Card(Id.DarkMagician, CardLocation.MonsterZone);
        var servant = bot.MonsterZone[1] = Card(Id.PharaohsServant, CardLocation.MonsterZone);
        typeof(ClientCard).GetProperty("Level").SetValue(normal, 7, null);
        typeof(ClientCard).GetProperty("Level").SetValue(servant, 7, null);
        bot.SpellZone[0] = gaze;
        gaze.Location = CardLocation.SpellZone;
        Check(Idle(null, Extra(Id.BigEye)) == Action.ToEndPhase, "preserve set Gaze material");
        Check(!ai.HaveSelectedCards(), "rejected Xyz queues nothing");
        bot.SpellZone[0] = null;
        Check(Idle(null, Extra(Id.BigEye)) == Action.SpSummon, "Big Eye rank seven fallback");
        ai.CleanSelectMaterials();
        var draco = Extra(Id.Dracossack);
        draco.Location = CardLocation.MonsterZone;
        Check(!ai.OnSelectEffectYn(draco, draco.Id * 16 + 1), "Dracossack will not tribute itself");
        Check(!ai.HaveSelectedCards(), "declined destruction queues nothing");
        var target = Card(Id.RedEyesDarkDragoon, CardLocation.MonsterZone);
        Chain(target);
        duel.SolvingChainIndex = 1;
        var high = Card(Id.DarkMagician, CardLocation.MonsterZone, 1);
        Check(Select(HintMsg.Destroy, Card(Id.MagiciansRod, CardLocation.MonsterZone, 1), high) == high, "Dragoon burn");
        Finish();
    }


    private void DeferredLink()
    {
        duel.Player = 1;
        var ip = bot.MonsterZone[6] = Card(Id.Masquerena, CardLocation.MonsterZone);
        var servant = bot.MonsterZone[1] = Card(Id.PharaohsServant, CardLocation.MonsterZone);
        var used = bot.MonsterZone[2] = Card(Id.RedEyesDarkDragoon, CardLocation.MonsterZone);
        var fresh = bot.MonsterZone[3] = Card(Id.RedEyesDarkDragoon, CardLocation.MonsterZone);
        Chain(Card(Id.MagiciansRod, CardLocation.MonsterZone, 1));
        Chain(used, 1);
        Finish();
        Chain(ip);
        duel.SolvingChainIndex = 1;
        var sp = Extra(Id.LittleKnight);
        Check(Select(HintMsg.SpSummon, Extra(Id.ApprenticeWitchling), sp) == sp, "deferred I:P selects S:P");
        Finish();
        Check(Select(HintMsg.LinkMaterial, servant, fresh, used, ip) == ip, "I:P material after CL1 ended");
        Check(Select(HintMsg.LinkMaterial, servant, fresh, used) == used, "deferred material preserves Servant and fresh Dragoon");
        ai.OnSpSummoning();
        Check(ai.Executor.OnSelectCard(new[] { servant, fresh, used }, 1, 1, HintMsg.LinkMaterial, false) == null,
            "summon attempt retires material context");
        Chain(ip);
        duel.SolvingChainIndex = 1;
        Select(HintMsg.SpSummon, sp);
        Finish();
        bot.MonsterZone[6] = null;
        Check(ai.Executor.OnSelectCard(new[] { servant, used }, 1, 1, HintMsg.LinkMaterial, false) == null,
            "lost I:P cannot affect another Link prompt");
    }

    private void NextDraw()
    {
        var soul = Card(Id.SoulServant, CardLocation.Hand);
        var gaze = Card(Id.GazeOfTimaeus, CardLocation.Hand);
        bot.Hand.Add(soul);
        bot.Hand.Add(gaze);
        var main = new MainPhase { CanEndPhase = true };
        main.SpellSetableCards.Add(soul);
        Check(ai.OnSelectIdleCmd(main).Action == Action.SetSpell, "set stranded Soul Servant");
        bot.Hand.Remove(soul);
        bot.SpellZone[0] = soul;
        soul.Location = CardLocation.SpellZone;
        soul.Position = (int)CardPosition.FaceDownDefence;
        duel.Player = 1;
        ai.OnNewTurn();
        Check(!ai.OnSelectEffectYn(soul, -1), "hold stack through opposing Main Phase");
        duel.Phase = DuelPhase.End;
        ai.OnNewPhase();
        Check(ai.OnSelectEffectYn(soul, -1), "stack in opposing End Phase");
        Chain(soul);
        duel.SolvingChainIndex = 1;
        var curtain = Card(Id.DarkMagicalCurtain);
        Check(Select(soul.Id * 16 + 2, Card(Id.DarkMagicalCircle), curtain) == curtain, "prepare Curtain for natural draw");
        Finish();
        Check(!ai.OnSelectEffectYn(soul, -1), "do not replace prepared draw");
    }

    private void ServantOpening()
    {
        var servant = Card(Id.PharaohsServant, CardLocation.Hand);
        var gaze = Card(Id.GazeOfTimaeus, CardLocation.Hand);
        var upstart = Card(Id.UpstartGoblin, CardLocation.Hand);
        bot.Hand.Add(servant);
        bot.Hand.Add(gaze);
        bot.Hand.Add(upstart);
        Check(Idle(null, null, servant, upstart) == Action.Activate && ai.LastDecisionSource.EndsWith(".UpstartGoblineff"),
            "dig and enable Destruction before lone Servant");
        bot.Hand.Remove(upstart);
        Check(Idle(null, null, servant) == Action.Activate, "Servant after spell");
        bot.Hand.Remove(servant);
        servant.Location = CardLocation.MonsterZone;
        bot.MonsterZone[0] = servant;
        Check(Idle(null, Extra(Id.DarkMagicianOfDestruction), gaze) == Action.SpSummon, "turn lone Servant into search");
        Check(Select(HintMsg.Remove, servant) == servant, "banish offered Servant");
        bot.MonsterZone[0] = null;
        var curtain = Card(Id.DarkMagicalCurtain, CardLocation.Hand);
        bot.Hand.Add(curtain);
        duel.Fields[1].MonsterZone[0] = Card(Id.MagiciansRod, CardLocation.MonsterZone, 1);
        var circle = Card(Id.DarkMagicalCircle, CardLocation.Hand);
        Check(Idle(null, null, curtain, circle) == Action.Activate && ai.LastDecisionSource.EndsWith(".OpeningCircle"),
            "Circle before Curtain going second");
    }


    private static DarkMagicianChecks Hand(Deck deck, params int[] printings)
    {
        var test = new DarkMagicianChecks(deck);
        var remaining = deck.Cards.ToList();
        foreach (int printing in printings)
        {
            var card = Card(printing, CardLocation.Hand);
            remaining.Remove(remaining.First(c => Card(c.Id).IsCode(card.Id)));
            test.bot.Deck.RemoveAt(test.bot.Deck.Count - 1);
            card.Sequence = test.bot.Hand.Count;
            test.bot.Hand.Add(card);
        }
        test.bot.SetInitialDeck(remaining);
        return test;
    }

    private MainPhase Offered(ClientCard normal, params ClientCard[] activations)
    {
        var main = duel.MainPhase = new MainPhase { CanEndPhase = true };
        if (normal != null)
            main.SummonableCards.Add(normal);
        foreach (ClientCard card in activations)
        {
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(card);
            int desc = card.IsCode(Id.DarkMagicalCircle, Id.UpstartGoblin) ? 0 : card.Id * 16;
            if (card.IsCode(Id.SoulServant) && card.Location == CardLocation.Grave)
                ++desc;
            main.ActivableDescs.Add(desc);
        }
        return main;
    }

    private object Prediction()
    {
        return ai.Executor.GetType().GetField("_prediction",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(ai.Executor);
    }

    private void Planned(MainPhase main, Action expected, int index, string label)
    {
        MainPhaseAction response = ai.OnSelectIdleCmd(main);
        string actual = response.Action + " #" + response.Index + " via " + ai.LastDecisionSource;
        Check(response.Action == expected && response.Index == index, label + " got " + actual);
        Check(Prediction() != null, label + " was not chosen by the planner, got " + actual);
    }

    private void FailedRod()
    {
        var rod = bot.Hand[0];
        var curtain = bot.Hand[1];
        var circle = bot.Hand[2];
        var ice = bot.Hand[3];
        Planned(Offered(rod, ice, curtain, circle), Action.Summon, 0,
            "An empty board favors the Rod search over Curtain and the WIND lock");
        object before = Prediction();
        Check(bot.Hand.Count == 5 && bot.Deck.Count == 35 && !ai.HaveSelectedCards(),
            "Planning did not consume the hand or enqueue the rejected activations");
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        bot.Hand.Remove(rod);
        bot.MonsterZone[0] = rod;
        rod.Location = CardLocation.MonsterZone;
        ai.OnMove(rod, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
        Check(ai.OnSelectEffectYn(rod, rod.Id * 16), "accept the summon trigger before interruption");
        Chain(rod);
        Chain(Card(Id.AshBlossom, CardLocation.Hand, 1));
        duel.SolvingChainIndex = 2;
        ai.OnChainSolved(2);
        Finish(true);
        Check(Prediction() == null && !ai.HaveSelectedCards(),
            "A failed search retires the prediction and pending choices");
        Planned(Offered(null, circle, curtain), Action.Activate, 1,
            "After Ash use the real Curtain in hand");
        Check(!ReferenceEquals(before, Prediction()) && bot.Hand.Contains(curtain) && bot.Hand.Count == 4,
            "No phantom search result or premature payment in the second forecast");
        duel.Turn++;
        duel.Player = 1;
        ai.OnNewTurn();
        Check(Prediction() == null, "turn change clears the forecast");
    }

    private static void PlannerDecisions(Deck deck)
    {
        var first = Hand(deck, Id.MagiciansRod, 41350418, Id.DarkMagicalCircle,
            Id.WindwitchIceBell, Id.SolemnStrike);
        first.FailedRod();

        var second = Hand(deck, Id.DarkMagicalCircle, 41350418, Id.MagicianNavigation,
            Id.SolemnStrike, Id.SolemnStrike);
        second.duel.Turn = 2;
        second.duel.Fields[1].MonsterZone[0] = Card(89631139, CardLocation.MonsterZone, 1);
        second.Planned(second.Offered(null, second.bot.Hand[1], second.bot.Hand[0]), Action.Activate, 1,
            "With an opposing target, establish Circle before Curtain");
        Check(second.bot.Hand[1].IsCode(Id.DarkMagicalCurtain) &&
            second.bot.GetCardCountInDeck(Id.DarkMagicalCurtain) == 2,
            "The Overframe Curtain and remaining deck count use the same effective identity");

        var wind = Hand(deck, Id.WindwitchIceBell, Id.AshBlossom, Id.AshBlossom,
            Id.SolemnStrike, Id.SolemnStrike);
        wind.Planned(wind.Offered(null, wind.bot.Hand[0]), Action.Activate, 0,
            "An empty wind opening can commit Ice Bell");
        var rod = Hand(deck, Id.MagiciansRod, Id.WindwitchIceBell, Id.AshBlossom,
            Id.SolemnStrike, Id.SolemnStrike);
        rod.Planned(rod.Offered(rod.bot.Hand[0], rod.bot.Hand[1]), Action.Summon, 0,
            "Adding a live Rod switches to the DARK route");
        var weak = Hand(deck, Id.DarkMagician, Id.DarkMagician, Id.DarkMagician,
            Id.SolemnStrike, Id.MagicianNavigation);
        Check(weak.ai.OnSelectIdleCmd(weak.Offered(null)).Action == Action.ToEndPhase &&
            weak.Prediction() == null && !weak.ai.HaveSelectedCards(),
            "No invented legal action or retained prediction after the last offer");

        var paid = Hand(deck, Id.SoulServant, Id.UpstartGoblin, Id.AshBlossom,
            Id.SolemnStrike, Id.SolemnStrike);
        var soul = paid.bot.Hand[0];
        var upstart = paid.bot.Hand[1];
        paid.Planned(paid.Offered(null, upstart, soul), Action.Activate, 1,
            "Stack a real starter before spending Upstart");
        paid.Chain(soul);
        paid.duel.SolvingChainIndex = 1;
        var curtain = Card(41350418);
        Check(paid.Select(soul.Id * 16 + 2, Card(Id.GazeOfTimaeus), curtain, Card(Id.MagiciansRod)) == curtain,
            "Choose a returned candidate, including the actual printing");
        paid.Finish();
        paid.bot.Hand.Remove(soul);
        soul.Location = CardLocation.Grave;
        paid.bot.Graveyard.Add(soul);
        paid.Planned(paid.Offered(null, upstart), Action.Activate, 0,
            "Consume the prepared card through Upstart");
    }

    private static void BudgetAndDraw(Deck deck)
    {
        const System.Reflection.BindingFlags instance = System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance;
        var test = Hand(deck, Id.UpstartGoblin, Id.AshBlossom, Id.AshBlossom,
            Id.SolemnStrike, Id.SolemnStrike);
        MainPhase main = test.Offered(null, test.bot.Hand[0]);
        test.Planned(main, Action.Activate, 0, "Upstart can draw even without a prepared top card");
        object future = test.Prediction();
        int unknown = (int)future.GetType().GetField("Unknown").GetValue(future);
        var hand = (List<int>)future.GetType().GetField("Hand").GetValue(future);
        Check(unknown == 1 && hand.Count == 4 && !hand.Contains(Id.UpstartGoblin)
            && !hand.Contains(Id.MagiciansRod) && !hand.Contains(Id.DarkMagicalCurtain),
            "An unobserved draw has no predetermined identity");
        object executor = test.ai.Executor;
        var type = executor.GetType();
        var choose = type.GetMethod("ChooseLine", instance);
        var slots = (System.Threading.SemaphoreSlim)type.GetField("SearchSlots",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        int permits = slots.CurrentCount;
        int held = 0;
        try
        {
            while (slots.Wait(0))
                held++;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            object plan = choose.Invoke(executor, new object[] { main });
            watch.Stop();
            Check(plan == null && slots.CurrentCount == 0 && watch.ElapsedMilliseconds < 1000,
                "Waiting for a busy shared planner respects the same search deadline");
        }
        finally
        {
            if (held > 0)
                slots.Release(held);
        }
        Check(permits > 0 && slots.CurrentCount == permits, "The timed out search leaked no permits");
        type.GetMethod("OnDisconnected", instance).Invoke(executor, new object[] { null });
        Check(test.Prediction() == null && choose.Invoke(executor, new object[] { main }) == null
            && slots.CurrentCount == permits, "Disconnect cancels future work and retires the forecast");
    }

    private static Deck AzaminaList(Deck stock)
    {
        var variant = new Deck();
        int[] replaced = { Id.WindwitchIceBell, Id.WindwitchGlassBell, Id.WindwitchSnowBell, 2314238 };
        foreach (var card in stock.Cards.Where(c => !replaced.Contains(c.Id)))
            variant.Cards.Add(card);
        foreach (int id in new[] { 97631303, 72270339, 66328392, 94845588, 53329234, 12266229 })
            variant.Cards.Add(NamedCard.Get(id));
        foreach (int id in new[] { 59400890, 37818795, 37818795, 65741786, 29301450,
            50277355, 34755994, 58036229, 5043010, 73391962, 27519978, 45112597, 98462037, 4993187, 46396218 })
            variant.ExtraCards.Add(NamedCard.Get(id));
        return variant;
    }

    private bool IsVariant()
    {
        return (bool)ai.Executor.GetType().GetField("_variant",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(ai.Executor);
    }

    private static void VariantDispatch(Deck deck)
    {
        const int witch = 72270339;
        Check(!new DarkMagicianChecks(deck).IsVariant(), "Stock DarkMagician keeps its WIND list");
        var variant = AzaminaList(deck);
        Check(variant.Cards.Count == 40 && variant.ExtraCards.Count == 15
            && variant.Cards.All(c => c != null) && variant.ExtraCards.All(c => c != null),
            "The complete Azamina test fixture is available from the configured database");
        var rod = Hand(variant, Id.MagiciansRod, Id.AshBlossom, Id.AshBlossom,
            Id.SolemnStrike, Id.SolemnStrike);
        Check(rod.IsVariant(), "The exact Azamina list enables variant planning");
        rod.Planned(rod.Offered(rod.bot.Hand[0]), Action.Summon, 0,
            "The variant Rod opener starts with the normal summon");
        var curtain = Hand(variant, 41350418, Id.AshBlossom, Id.AshBlossom,
            Id.SolemnStrike, Id.SolemnStrike);
        curtain.Planned(curtain.Offered(null, curtain.bot.Hand[0]), Action.Activate, 0,
            "The variant Curtain opener accepts the actual printing");
        var starter = Hand(variant, witch, Id.AshBlossom, Id.AshBlossom,
            Id.SolemnStrike, Id.SolemnStrike);
        MainPhase main = starter.Offered(null);
        main.SpecialSummonableCards.Add(starter.bot.Hand[0]);
        starter.Planned(main, Action.SpSummon, 0, "Witch starts through the offered special summon");
        Check(starter.bot.Hand.Count == 5 && starter.bot.Deck.Count == 35,
            "The predicted Witch cost has not changed either collection");
        var absent = AzaminaList(deck);
        absent.Cards[absent.Cards.Count - 1] = NamedCard.Get(Id.WindwitchIceBell);
        Check(!new DarkMagicianChecks(absent).IsVariant(), "Swapping a required main singleton disables the variant");
        absent = AzaminaList(deck);
        absent.ExtraCards[absent.ExtraCards.Count - 1] = NamedCard.Get(Id.CrystalWingSynchroDragon);
        Check(!new DarkMagicianChecks(absent).IsVariant(), "Swapping one required Extra Deck card disables the variant");
    }

    private static void ControlChoices(Deck deck)
    {
        foreach (bool active in new[] { false, true })
        foreach (bool discard in new[] { false, true })
        {
            var test = new DarkMagicianChecks(deck);
            var soul = test.bot.SpellZone[0] = Card(Id.EternalSoul, CardLocation.SpellZone);
            if (!active)
                soul.Position = (int)CardPosition.FaceDownDefence;
            var gaze = test.bot.SpellZone[1] = Card(Id.GazeOfTimaeus, CardLocation.SpellZone);
            test.bot.MonsterZone[0] = Card(Id.DarkMagician, CardLocation.MonsterZone);
            if (discard)
                test.bot.Hand.Add(Card(Id.AshBlossom, CardLocation.Hand));
            test.Chain(gaze);
            test.duel.SolvingChainIndex = 1;
            var dragoon = test.Extra(Id.RedEyesDarkDragoon);
            var knight = test.Extra(Id.DarkMagicianTheDragonKnight);
            Check(test.Select(HintMsg.SpSummon, dragoon, knight) == (active && !discard ? knight : dragoon),
                "Gaze weighs an active Eternal Soul " + active + " against a Dragoon discard " + discard);
            test.Finish();
        }

        var sweep = new DarkMagicianChecks(deck);
        sweep.duel.Turn = 2;
        sweep.duel.Player = 1;
        var servant = sweep.bot.MonsterZone[0] = Card(Id.PharaohsServant, CardLocation.MonsterZone);
        typeof(ClientCard).GetProperty("Alias").SetValue(servant, Id.DarkMagician, null);
        var reserve = sweep.bot.SpellZone[0] = Card(Id.GazeOfTimaeus, CardLocation.SpellZone);
        reserve.Position = (int)CardPosition.FaceDownDefence;
        sweep.bot.Hand.Add(Card(Id.DarkMagicAttack, CardLocation.Hand));
        Check(!sweep.ai.OnSelectEffectYn(reserve, -1), "Keep the sole Pharaoh for a live spell wipe");
        Check(!sweep.ai.OnSelectEffectYn(servant, servant.Id * 16 + 1), "Do not discard into an empty backrow");
        for (int i = 0; i < 2; ++i)
        {
            var set = sweep.duel.Fields[1].SpellZone[i] = Card(0, CardLocation.SpellZone, 1);
            set.Position = (int)CardPosition.FaceDownDefence;
        }
        Check(sweep.ai.OnSelectEffectYn(servant, servant.Id * 16 + 1), "Two opposing sets justify Pharaoh's wipe");

        var recycle = new DarkMagicianChecks(deck);
        recycle.duel.Turn = 2;
        recycle.duel.Player = 1;
        var rod = Card(Id.MagiciansRod, CardLocation.Grave);
        recycle.bot.Graveyard.Add(rod);
        var vanilla = recycle.bot.MonsterZone[0] = Card(Id.DarkMagician, CardLocation.MonsterZone);
        Check(!recycle.ai.OnSelectEffectYn(rod, rod.Id * 16 + 1), "Preserve the only live Dark Magician");
        var glass = recycle.bot.MonsterZone[1] = Card(Id.WindwitchGlassBell, CardLocation.MonsterZone);
        Check(recycle.ai.OnSelectEffectYn(rod, rod.Id * 16 + 1), "An expendable Glass Bell permits Rod recovery");
        Check(recycle.Select(HintMsg.Release, vanilla, glass) == glass,
            "The recovery pays with the offered Glass Bell, preserving the Dark Magician");
    }

    private static ClientCard PublicMonster(int id, int player, int attack, bool disabled = false)
    {
        var card = Card(id, CardLocation.MonsterZone, player);
        typeof(ClientCard).GetProperty("BaseAttack").SetValue(card, card.Data.Attack, null);
        typeof(ClientCard).GetProperty("Attack").SetValue(card, attack, null);
        if (disabled)
            typeof(ClientCard).GetProperty("Disabled").SetValue(card, 1, null);
        return card;
    }

    private static void MonsterImmunity(Deck deck)
    {
        const int divine = 5383983;
        const int nova = 30270176;
        const int blueEyes = 89631139;
        foreach (var row in new[]
        {
            new { Id = divine, Power = 3300, Eye = 2600, Disabled = false, CanSteal = false },
            new { Id = divine, Power = 2600, Eye = 2600, Disabled = false, CanSteal = true },
            new { Id = divine, Power = 3300, Eye = 2600, Disabled = true, CanSteal = true },
            new { Id = divine, Power = 3300, Eye = 3500, Disabled = false, CanSteal = true },
            new { Id = nova, Power = 3000, Eye = 3500, Disabled = false, CanSteal = false }
        })
        {
            var test = new DarkMagicianChecks(deck);
            var eye = test.bot.MonsterZone[0] = PublicMonster(Id.BigEye, 0, row.Eye);
            eye.RawOverlays.Add(Id.DarkMagician);
            var defender = test.duel.Fields[1].MonsterZone[0] = PublicMonster(row.Id, 1, row.Power, row.Disabled);
            Check(test.ai.OnSelectEffectYn(eye, eye.Id * 16) == row.CanSteal,
                "Big Eye at " + row.Eye + " vs " + defender.Id + " at " + row.Power +
                ", disabled " + row.Disabled + " expects steal " + row.CanSteal);
            if (!row.CanSteal)
            {
                Check(!test.ai.HaveSelectedCards(), "A refused steal leaves no pending cost or target");
                var live = test.duel.Fields[1].MonsterZone[1] = PublicMonster(blueEyes, 1, 3000);
                Check(test.ai.OnSelectEffectYn(eye, eye.Id * 16), "A vulnerable alternative restores the steal");
                var cost = Card(Id.DarkMagician, CardLocation.Overlay);
                Check(test.Select(HintMsg.RemoveXyz, cost) == cost
                    && test.Select(HintMsg.Control, defender, live) == live,
                    "Detach one offered material for the vulnerable target");
            }
        }

        foreach (int id in new[] { Id.RedEyesDarkDragoon, Id.LittleKnight, Id.DarkMagicalCircle })
        {
            var test = new DarkMagicianChecks(deck);
            var immune = test.duel.Fields[1].MonsterZone[0] = PublicMonster(divine, 1, 4000);
            var other = test.duel.Fields[1].MonsterZone[1] = PublicMonster(Id.MagiciansRod, 1, 1600);
            bool spell = id == Id.DarkMagicalCircle;
            var source = spell ? Card(id, CardLocation.SpellZone) : PublicMonster(id, 0, id == Id.LittleKnight ? 1600 : 3000);
            if (spell)
                test.bot.SpellZone[0] = source;
            else
                test.bot.MonsterZone[0] = source;
            test.Chain(source);
            test.duel.SolvingChainIndex = id == Id.RedEyesDarkDragoon ? 1 : 0;
            int hint = id == Id.RedEyesDarkDragoon ? HintMsg.Destroy : HintMsg.Remove;
            Check(test.Select(hint, immune, other) == (spell ? immune : other),
                "Monster immunity applies to Dragoon and S:P, while Circle can banish the public threat " + id);
        }

        var az = new DarkMagicianChecks(AzaminaList(deck));
        var sheep = az.bot.MonsterZone[5] = Card(50277355, CardLocation.MonsterZone);
        sheep.Sequence = 5;
        int available = (1 << 1) | (1 << 2) | (1 << 3);
        Check(az.ai.Executor.OnSelectPlace(Id.RedEyesDarkDragoon, 0, CardLocation.MonsterZone, available) == 1 << 2,
            "The other Cross-Sheep arrow receives Dragoon if zone zero is unavailable");
    }

    private static void BattleGaze(Deck deck)
    {
        foreach (string condition in new[] { "finish", "3001 LP", "unused attack", "unable to attack",
            "other damage", "enemy backrow", "no Dragoon", "chain", "Waboku", "S:P", "negated S:P", "WIND" })
        {
            var test = new DarkMagicianChecks(deck);
            var enemy = test.duel.Fields[1];
            test.duel.Turn = 5;
            test.duel.Phase = DuelPhase.BattleStart;
            test.ai.OnNewPhase();
            var servant = test.bot.MonsterZone[0] = Card(88570004, CardLocation.MonsterZone);
            typeof(ClientCard).GetProperty("Alias").SetValue(servant, Id.DarkMagician, null);
            var gaze = test.bot.SpellZone[0] = Card(Id.GazeOfTimaeus, CardLocation.SpellZone);
            gaze.Position = (int)CardPosition.FaceDownDefence;
            var battle = test.duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true };
            enemy.LifePoints = 5500;
            if (condition != "unable to attack")
            {
                servant.CanDirectAttack = true;
                battle.AttackableCards.Add(servant);
                var offered = test.ai.OnSelectBattleCmd(battle);
                Check(offered.Action == BattlePhaseAction.BattleAction.Attack, "Servant attacks before Gaze");
            }
            if (condition != "unused attack")
            {
                servant.Attacked = true;
                servant.CanDirectAttack = false;
                battle = test.duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true };
            }
            enemy.LifePoints = condition == "3001 LP" ? 3001 : 3000;
            if (condition == "enemy backrow")
                enemy.SpellZone[0] = Card(Id.SolemnStrike, CardLocation.SpellZone, 1);
            if (condition == "no Dragoon")
                foreach (var card in test.bot.ExtraDeck.Where(c => c.IsCode(Id.RedEyesDarkDragoon)).ToList())
                    test.bot.ExtraDeck.Remove(card);
            if (condition == "other damage")
            {
                var other = test.bot.MonsterZone[1] = Card(89631139, CardLocation.MonsterZone);
                other.CanDirectAttack = true;
                battle.AttackableCards.Add(other);
            }
            if (condition == "Waboku" || condition == "chain")
            {
                test.Chain(Card(Id.Waboku, CardLocation.SpellZone, 1));
                if (condition != "chain")
                    test.Finish();
            }
            if (condition.EndsWith("S:P"))
            {
                test.Chain(Card(Id.LittleKnight, CardLocation.MonsterZone));
                test.Finish(condition == "negated S:P");
            }
            if (condition == "WIND")
            {
                test.Chain(Card(Id.WindwitchIceBell, CardLocation.Hand));
                test.Finish();
            }
            int pick = test.ai.OnSelectChain(new[] { gaze }, new[] { gaze.Id * 16 }, new[] { false });
            bool finish = condition == "finish" || condition == "negated S:P";
            Check(pick == (finish ? 0 : -1), "Battle Gaze " + condition + " got " + pick);
            if (!finish)
                continue;
            test.Chain(gaze);
            var fresh = Card(Id.DarkMagician, CardLocation.MonsterZone);
            Check(test.Select(HintMsg.ToDeck, fresh, servant) == servant, "Use only the spent Servant");
            test.duel.SolvingChainIndex = 1;
            var dragoon = test.Extra(Id.RedEyesDarkDragoon);
            test.bot.SpellZone[1] = Card(Id.EternalSoul, CardLocation.SpellZone);
            Check(test.Select(HintMsg.SpSummon, test.Extra(Id.DarkMagicianTheDragonKnight), dragoon) == dragoon,
                "The battle finish takes Dragoon even when Soul is live");
        }
    }

    private static DarkMagicianChecks LastGlass(Deck deck, int life)
    {
        var test = Hand(deck, Id.WindwitchIceBell, Id.WindwitchGlassBell, Id.WindwitchSnowBell,
            Id.WindwitchGlassBell, Id.DarkMagician);
        var used = test.bot.Hand[3];
        test.bot.Hand.Remove(used);
        used.Location = CardLocation.Grave;
        test.bot.Graveyard.Add(used);
        test.duel.Turn = 4;
        test.duel.Fields[1].LifePoints = life;
        test.duel.Fields[1].MonsterZone[0] = Card(15291624, CardLocation.MonsterZone, 1);
        return test;
    }

    private static void WindwitchFromHand(Deck deck)
    {
        foreach (int life in new[] { 2400, 4300 })
        {
            var test = LastGlass(deck, life);
            var ice = test.bot.Hand[0];
            var glass = test.bot.Hand[1];
            var snow = test.bot.Hand[2];
            string label = "Last Glass and Snow in hand under Colossus at " + life;
            Check(!test.bot.HasInDeck(glass.Id, snow.Id) && test.bot.HasInDeck(ice.Id),
                label + " leaves only Ice in the Deck");
            test.Planned(test.Offered(glass, ice), Action.Activate, 0, label);
            test.Chain(ice);
            test.duel.SolvingChainIndex = 1;
            test.bot.Hand.Remove(ice);
            ice.Location = CardLocation.MonsterZone;
            test.bot.MonsterZone[0] = ice;
            Check(!test.ai.OnSelectYesNo(ice.Id * 16 + 1), label + " declines the second Ice");
            test.Finish();
            Check(test.ai.OnSelectEffectYn(ice, ice.Id * 16 + 2), label + " accepts the burn");
            test.Chain(ice, 2);
            test.Finish();
            test.duel.Fields[1].LifePoints -= 500;
            test.Planned(test.Offered(glass), Action.Summon, 0, label + " Normal Summon Glass");
            test.duel.LastSummonPlayer = 0;
            test.ai.OnSummoning();
            test.bot.Hand.Remove(glass);
            glass.Location = CardLocation.MonsterZone;
            test.bot.MonsterZone[1] = glass;
            Check(!test.ai.OnSelectEffectYn(glass, glass.Id * 16), label + " no search through Colossus");
            test.Planned(test.Offered(null, snow), Action.Activate, 0, label + " Special Summon Snow");
            test.bot.Hand.Remove(snow);
            snow.Location = CardLocation.MonsterZone;
            test.bot.MonsterZone[2] = snow;
            var winter = test.Extra(Id.WindwitchWinterBell);
            var next = test.Offered(null);
            next.SpecialSummonableCards.Add(test.Extra(Id.ClearWingFastDragon));
            winter.ActionIndex[(int)Action.SpSummon] = 1;
            next.SpecialSummonableCards.Add(winter);
            test.Planned(next, Action.SpSummon, 1, label + " Winter before Clear Wing");
            var pair = test.ai.OnSelectCard(new[] { snow, glass, ice }, 2, 2, HintMsg.SynchroMaterial, false);
            Check(pair.Contains(ice) && pair.Contains(glass), label + " preserves Snow");
            test.bot.ExtraDeck.Remove(winter);
            test.bot.MonsterZone[0] = winter;
            test.bot.MonsterZone[1] = null;
            winter.Location = CardLocation.MonsterZone;
            next = test.Offered(null);
            next.SpecialSummonableCards.Add(test.Extra(Id.CrystalWingSynchroDragon));
            test.Planned(next, Action.SpSummon, 0, label + " Crystal Wing");
        }
        foreach (string restriction in new[] { "normal spent", "Winda", "prior DARK Extra Deck", "Maxx C" })
        {
            var test = LastGlass(deck, 4300);
            if (restriction == "normal spent")
            {
                test.duel.LastSummonPlayer = 0;
                test.ai.OnSummoning();
            }
            if (restriction == "Winda")
                test.duel.Fields[1].MonsterZone[1] = Card(94977269, CardLocation.MonsterZone, 1);
            if (restriction == "prior DARK Extra Deck")
            {
                test.duel.SummoningCards.Add(Card(Id.RedEyesDarkDragoon, CardLocation.MonsterZone));
                test.ai.OnSpSummoned();
                test.duel.SummoningCards.Clear();
            }
            if (restriction == "Maxx C")
            {
                test.Chain(Card(Id.MaxxC, CardLocation.Hand, 1));
                test.Finish();
            }
            var main = test.Offered(restriction == "normal spent" ? null : test.bot.Hand[1], test.bot.Hand[0]);
            Check(test.ai.OnSelectIdleCmd(main).Action != Action.Activate && test.Prediction() == null,
                "No dry Ice route with " + restriction);
        }
    }

    private static void IceBellDamage(Deck deck)
    {
        foreach (bool fallback in new[] { false, true })
        foreach (bool winda in new[] { true, false })
        foreach (bool dry in new[] { false, true })
        {
            var test = dry
                ? Hand(deck, Id.WindwitchIceBell, Id.WindwitchIceBell, Id.WindwitchGlassBell,
                    Id.WindwitchGlassBell, Id.WindwitchSnowBell)
                : Hand(deck, Id.WindwitchIceBell, Id.AshBlossom, Id.AshBlossom, Id.SolemnStrike, Id.SolemnStrike);
            test.duel.Turn = 2;
            test.duel.Fields[1].LifePoints = 500;
            test.duel.Fields[1].MonsterZone[0] = Card(winda ? 94977269 : 89631139, CardLocation.MonsterZone, 1);
            if (fallback)
                test.ai.Executor.GetType().GetField("_ready", System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance).SetValue(test.ai.Executor, false);
            var ice = test.bot.Hand[0];
            var main = test.Offered(dry ? test.bot.Hand[2] : null, ice);
            string label = "Ice Bell lethal, Winda " + winda + ", empty WIND pool " + dry + ", fallback " + fallback;
            var response = test.ai.OnSelectIdleCmd(main);
            Check(response.Action == Action.Activate && response.Index == 0 &&
                (test.Prediction() == null) == fallback, label);
            test.Chain(ice);
            test.duel.SolvingChainIndex = 1;
            test.bot.Hand.Remove(ice);
            ice.Location = CardLocation.MonsterZone;
            test.bot.MonsterZone[0] = ice;
            if (winda && !dry)
                Check(!test.ai.OnSelectYesNo(ice.Id * 16 + 1), label + " declines an optional second summon");
            test.Finish();
            Check(test.ai.OnSelectEffectYn(ice, ice.Id * 16 + 2), label + " takes the damage trigger");
        }

        foreach (bool spent in new[] { false, true })
        foreach (bool fallback in new[] { false, true })
        {
            var test = Hand(deck, Id.WindwitchIceBell, Id.AshBlossom, Id.AshBlossom,
                Id.SolemnStrike, Id.SolemnStrike);
            test.duel.Turn = 2;
            test.duel.Fields[1].LifePoints = spent ? 500 : 501;
            test.duel.Fields[1].MonsterZone[0] = Card(94977269, CardLocation.MonsterZone, 1);
            if (spent)
            {
                test.duel.SummoningCards.Add(Card(Id.DarkMagician, CardLocation.MonsterZone));
                test.ai.OnSpSummoned();
                test.duel.SummoningCards.Clear();
            }
            if (fallback)
                test.ai.Executor.GetType().GetField("_ready", System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance).SetValue(test.ai.Executor, false);
            var main = test.Offered(null, test.bot.Hand[0]);
            Check(test.ai.OnSelectIdleCmd(main).Action == Action.ToEndPhase && test.Prediction() == null,
                "No lethal Ice Bell line with Winda, spent " + spent + ", fallback " + fallback);
        }
    }

    // Populate the values supplied by the field update, including the current
    // level, race and attribute used to decide whether Destruction is available.
    private ClientCard FieldMonster(ClientCard card, int zone)
    {
        bot.Hand.Remove(card);
        bot.MonsterZone[zone] = card;
        card.Location = CardLocation.MonsterZone;
        card.Sequence = zone;
        typeof(ClientCard).GetProperty("Level").SetValue(card, card.Data.Level, null);
        typeof(ClientCard).GetProperty("Attribute").SetValue(card, card.Data.Attribute, null);
        typeof(ClientCard).GetProperty("Race").SetValue(card, card.Data.Race, null);
        return card;
    }

    private static void CurtainUnderDrawEffects(Deck deck)
    {
        const int fuwalos = 42141493;
        const int purulia = 84192580;
        foreach (int tax in new[] { fuwalos, purulia, Id.MaxxC })
        foreach (bool negated in new[] { true, false })
        {
            var test = Hand(deck, 41350418, Id.DarkMagician, Id.SolemnStrike, Id.SolemnStrike, Id.DarkMagician);
            var curtain = test.bot.Hand[0];
            var held = test.bot.Hand[1];
            var fromDeck = Card(Id.DarkMagician);
            string label = "Curtain source under " + tax + ", negated " + negated;
            test.Chain(Card(tax, CardLocation.Hand, 1));
            test.Finish(negated);
            test.bot.Hand.Remove(curtain);
            curtain.Location = CardLocation.SpellZone;
            test.Chain(curtain);
            test.duel.SolvingChainIndex = 1;
            var expected = tax == fuwalos && !negated ? held : fromDeck;
            Check(test.ai.OnSelectYesNo(curtain.Id * 16 + 1), label + " accepts a summon");
            Check(test.Select(HintMsg.SpSummon, held, fromDeck) == expected, label);
            test.FieldMonster(expected, 0);
            test.Finish();
            if (expected != held)
                continue;
            test.duel.Turn++;
            test.duel.Player = 1;
            test.ai.OnNewTurn();
            test.ai.OnNewPhase();
            // The other player's Curtain also offers this client a summon.
            test.Chain(Card(41350418, CardLocation.SpellZone, 1));
            test.duel.SolvingChainIndex = 1;
            var fresh = Card(Id.DarkMagician);
            var heldAgain = test.bot.Hand.First(c => c.IsCode(Id.DarkMagician));
            Check(test.Select(HintMsg.SpSummon, heldAgain, fresh) == fresh,
                label + " draw effect expires next turn");
            test.Finish();
        }
    }

    private static void ShortFusion(Deck deck)
    {
        foreach (int tax in new[] { Id.MaxxC, 42141493 })
        foreach (bool negated in new[] { true, false })
        foreach (int life in new[] { 1500, 1501 })
        {
            // Rod has been Normal Summoned and Curtain supplied the vanilla
            // and Gaze. Reconstruct the observed resources before the next idle.
            var test = Hand(deck, Id.MagiciansRod, 41350418, Id.GazeOfTimaeus,
                Id.DarkMagician, Id.WindwitchIceBell, Id.SolemnStrike, Id.SolemnStrike);
            var rod = test.bot.Hand[0];
            var curtain = test.bot.Hand[1];
            var gaze = test.bot.Hand[2];
            var vanilla = test.bot.Hand[3];
            test.bot.LifePoints = life;
            string label = "Rod and Curtain under " + tax + ", negated " + negated + ", LP " + life;
            test.Chain(Card(tax, CardLocation.Hand, 1));
            test.Finish(negated);
            test.duel.LastSummonPlayer = 0;
            test.ai.OnSummoning();
            test.FieldMonster(rod, 0);
            test.bot.Hand.Remove(curtain);
            curtain.Location = CardLocation.SpellZone;
            test.Chain(curtain);
            test.duel.SolvingChainIndex = 1;
            test.FieldMonster(vanilla, 1);
            test.duel.SummoningCards.Add(vanilla);
            test.ai.OnSpSummoned();
            test.duel.SummoningCards.Clear();
            test.Finish();
            curtain.Location = CardLocation.Grave;
            test.bot.Graveyard.Add(curtain);
            var main = test.Offered(null, gaze);
            main.SpellSetableCards.Add(test.bot.Hand.First(c => c.Id == Id.SolemnStrike));
            gaze.ActionIndex[(int)Action.SetSpell] = 1;
            main.SpellSetableCards.Add(gaze);
            var destruction = test.Extra(Id.DarkMagicianOfDestruction);
            destruction.ActionIndex[(int)Action.SpSummon] = 1;
            main.SpecialSummonableCards.Add(test.Extra(Id.Masquerena));
            main.SpecialSummonableCards.Add(destruction);
            if (negated)
            {
                test.Planned(main, Action.SpSummon, 1, label + " full route");
                Check(test.Select(HintMsg.Remove, vanilla) == vanilla, label + " banish the available vanilla");
            }
            else if (tax == Id.MaxxC && life > 1500)
            {
                test.Planned(main, Action.SetSpell, 1, label + " reserve Gaze with Strike protection");
                Check(!test.ai.HaveSelectedCards(), label + " setting Gaze needs no material");
            }
            else
            {
                test.Planned(main, Action.Activate, 0, label + " immediate Gaze");
                test.Chain(gaze);
                Check(test.Select(HintMsg.ToDeck, vanilla) == vanilla, label + " use the vanilla");
                test.duel.SolvingChainIndex = 1;
                var dragoon = test.Extra(Id.RedEyesDarkDragoon);
                Check(test.Select(HintMsg.SpSummon, test.Extra(Id.DarkMagicianTheDragonKnight), dragoon) == dragoon,
                    label + " single extra summon gives a live negate");
                test.Finish();
            }
        }
    }

    private static void NavigationDefense(Deck deck)
    {
        foreach (bool stopped in new[] { false, true })
        {
            var test = Hand(deck, Id.DarkMagician, Id.EternalSoul, Id.MagicianNavigation);
            var soul = test.bot.Hand[1];
            var nav = test.bot.Hand[2];
            test.bot.Hand.Remove(soul);
            test.bot.Hand.Remove(nav);
            test.bot.SpellZone[0] = soul;
            test.bot.SpellZone[1] = nav;
            soul.Location = nav.Location = CardLocation.SpellZone;
            soul.Position = nav.Position = (int)CardPosition.FaceDownDefence;
            test.duel.Turn = 4;
            test.duel.Player = 1;
            test.duel.Phase = DuelPhase.BattleStart;
            test.duel.Fields[1].MonsterZone[0] = PublicMonster(Id.MagiciansRod, 1, 1600);
            test.ai.OnNewTurn();
            test.ai.OnNewPhase();
            Check(test.ai.OnSelectChain(new[] { soul, nav }, new[] { 0, 0 }, new[] { false, false }) == 1,
                "Navigation can defend while Eternal Soul remains hidden");
            test.Chain(nav);
            if (stopped)
            {
                test.Chain(Card(Id.AshBlossom, CardLocation.Hand, 1));
                test.duel.SolvingChainIndex = 2;
                test.ai.OnChainSolved(2);
                test.Finish(true);
                test.bot.SpellZone[1] = null;
                Check(test.ai.OnSelectEffectYn(soul, 0), "Eternal Soul still defends when Ash stops Navigation");
                continue;
            }
            test.duel.SolvingChainIndex = 1;
            var dm = test.FieldMonster(test.Select(HintMsg.SpSummon, test.bot.Hand[0]), 0);
            var apprentice = Card(Id.ApprenticeLllusionMagician);
            Check(test.Select(HintMsg.SpSummon, Card(Id.MagiciansRod), apprentice) == apprentice,
                "Navigation summons Apprentice to rebuild the hand");
            test.FieldMonster(apprentice, 1);
            test.Finish();
            test.bot.SpellZone[1] = null;
            Check(test.ai.OnSelectEffectYn(apprentice, apprentice.Id * 16), "Take the Apprentice search");
            test.Chain(apprentice);
            test.duel.SolvingChainIndex = 1;
            var spare = test.Select(HintMsg.AddToHand, Card(Id.DarkMagician));
            spare.Location = CardLocation.Hand;
            test.bot.Hand.Add(spare);
            test.Finish();
            Check(!test.ai.OnSelectEffectYn(soul, 0) && !test.ai.HaveSelectedCards(),
                "Keep Eternal Soul hidden against an attacker already covered by Navigation");
            test.duel.Phase = DuelPhase.End;
            test.ai.OnNewPhase();
            Check(!test.ai.OnSelectEffectYn(soul, 0), "Keep Soul hidden until it has a job");
            test.duel.Turn++;
            test.duel.Player = 0;
            test.duel.Phase = DuelPhase.Main1;
            test.ai.OnNewTurn();
            test.ai.OnNewPhase();
            test.Chain(Card(14087893, CardLocation.SpellZone, 1)); // Book of Moon
            test.duel.ChainTargets.Add(dm);
            Check(test.ai.OnSelectEffectYn(soul, 0),
                "A later effect targeting the Dark Magician justifies protection");
        }
    }

    private static void RankSevenPressure(Deck deck)
    {
        foreach (int power in new[] { 3000, 4600 })
        {
            var test = Hand(deck, Id.DarkMagician, Id.DarkMagician, Id.ApprenticeLllusionMagician);
            var first = test.FieldMonster(test.bot.Hand[0], 0);
            var second = test.FieldMonster(test.bot.Hand[0], 1);
            var target = test.duel.Fields[1].MonsterZone[0] = PublicMonster(89631139, 1, power);
            test.duel.Turn = 6;
            test.ai.OnNewTurn();
            test.ai.OnNewPhase();
            var eye = test.Extra(Id.BigEye);
            var main = test.Offered(null);
            main.CanBattlePhase = true;
            main.SpecialSummonableCards.Add(eye);
            var action = test.ai.OnSelectIdleCmd(main);
            if (power == 3000)
            {
                Check(action.Action == Action.ToBattlePhase && !test.ai.HaveSelectedCards(),
                    "Keep two attackers when Apprentice wins combat");
                continue;
            }
            Check(action.Action == Action.SpSummon, "Use Big Eye when even an Apprentice boost falls short");
            var pair = test.ai.OnSelectCard(new[] { first, second }, 2, 2, HintMsg.XyzMaterial, false);
            Check(pair.Contains(first) && pair.Contains(second), "Two distinct offered level sevens");
            test.ai.CleanSelectMaterials();
            test.bot.MonsterZone[1] = null;
            test.bot.ExtraDeck.Remove(eye);
            test.FieldMonster(eye, 0);
            eye.RawOverlays.Add(first.RawId);
            eye.RawOverlays.Add(second.RawId);
            Check(test.ai.OnSelectEffectYn(eye, eye.Id * 16), "Take the boosted attacker");
            var cost = Card(Id.DarkMagician, CardLocation.Overlay);
            Check(test.Select(HintMsg.RemoveXyz, cost) == cost && test.Select(HintMsg.Control, target) == target,
                "Detach one material and select the offered monster");
        }
    }

    private static void GraveyardLock(Deck deck)
    {
        const int valley = 47355498;
        foreach (bool disabled in new[] { false, true })
        {
            var test = Hand(deck, Id.GazeOfTimaeus, Id.DarkMagician, Id.DarkMagician, Id.AshBlossom);
            var gaze = test.bot.Hand[0];
            var grave = test.bot.Hand[1];
            var field = test.bot.Hand[2];
            test.bot.Hand.Remove(grave);
            test.bot.Graveyard.Add(grave);
            grave.Location = CardLocation.Grave;
            var lockCard = test.duel.Fields[1].SpellZone[5] = Card(valley, CardLocation.SpellZone, 1);
            lockCard.Sequence = 5;
            if (disabled)
                typeof(ClientCard).GetProperty("Disabled").SetValue(lockCard, 1, null);
            test.duel.Turn = 5;
            test.ai.OnNewTurn();
            test.ai.OnNewPhase();
            if (!disabled)
            {
                Check(test.ai.OnSelectIdleCmd(test.Offered(null, gaze)).Action == Action.ToEndPhase
                    && test.Prediction() == null && !test.ai.HaveSelectedCards(),
                    "No Gaze into a graveyard locked by Necrovalley");
            }
            test.FieldMonster(field, 0);
            test.Planned(test.Offered(null, gaze), Action.Activate, 0, "A field name keeps Gaze live");
            test.Chain(gaze);
            Check(test.Select(HintMsg.ToDeck, grave, field) == (disabled ? grave : field),
                "Use the field name only while Necrovalley is active");
            test.Finish();

            var recovery = Hand(deck, Id.MagiciansRod, Id.DarkMagician, Id.WindwitchGlassBell);
            var rod = recovery.bot.Hand[0];
            var dm = recovery.bot.Hand[1];
            var glass = recovery.FieldMonster(recovery.bot.Hand[2], 0);
            recovery.bot.Hand.Clear();
            rod.Location = dm.Location = CardLocation.Grave;
            recovery.bot.Graveyard.Add(rod);
            recovery.bot.Graveyard.Add(dm);
            recovery.duel.Fields[1].SpellZone[5] = lockCard;
            recovery.duel.Turn = 6;
            recovery.duel.Player = 1;
            recovery.duel.Phase = DuelPhase.End;
            recovery.ai.OnNewTurn();
            recovery.ai.OnNewPhase();
            Check(recovery.ai.OnSelectEffectYn(rod, rod.Id * 16 + 1) == disabled,
                "Pay a tribute only when Rod can leave the graveyard");
            if (disabled)
                Check(recovery.Select(HintMsg.Release, glass) == glass,
                    "Tribute the spare Spellcaster when Rod can return");
            Check(!recovery.ai.HaveSelectedCards(), "No stale tribute selection");
            recovery.duel.Turn++;
            recovery.duel.Player = 0;
            recovery.duel.Phase = DuelPhase.Main1;
            recovery.ai.OnNewTurn();
            recovery.ai.OnNewPhase();
            var soul = recovery.bot.SpellZone[0] = Card(Id.EternalSoul, CardLocation.SpellZone);
            Check(recovery.ai.OnSelectEffectYn(soul, 0) == disabled,
                "Do not choose an impossible graveyard revival under Necrovalley");
        }
    }

    private static void KeepPermanentAttacker(Deck deck)
    {
        // Two 1000 ATK Normals leave 2100 damage before fusion and 2600 after.
        foreach (int life in new[] { 2100, 2601, 2400 })
        {
            var pair = Hand(deck, 88570004, Id.GazeOfTimaeus, Id.SolemnStrike);
            var pharaoh = pair.FieldMonster(pair.bot.Hand[0], 0);
            typeof(ClientCard).GetProperty("Alias").SetValue(pharaoh, Id.DarkMagician, null);
            var knight = pair.Extra(Id.LittleKnight);
            pair.bot.ExtraDeck.Remove(knight);
            pair.FieldMonster(knight, 5);
            var response = pair.Backrow(Id.GazeOfTimaeus, 0);
            var opponent = pair.duel.Fields[1];
            opponent.LifePoints = life;
            opponent.MonsterZone[0] = PublicMonster(8058240, 1, 1000); // Binding Chain
            opponent.MonsterZone[1] = PublicMonster(15303296, 1, 1000); // Ryu-Kishin
            opponent.MonsterZone[1].Sequence = 1;
            pair.duel.Turn = 5;
            pair.ai.OnNewTurn();
            pair.ai.OnNewPhase();
            var idle = pair.Offered(null, response);
            idle.CanBattlePhase = true;
            Check(pair.ai.OnSelectIdleCmd(idle).Action == (life == 2400 ? Action.Activate : Action.ToBattlePhase),
                "Spend Gaze only when it creates lethal through both Normals at " + life);
        }

        var hidden = Hand(deck, 88570004, Id.GazeOfTimaeus, Id.SolemnStrike);
        var onlyName = hidden.FieldMonster(hidden.bot.Hand[0], 0);
        typeof(ClientCard).GetProperty("Alias").SetValue(onlyName, Id.DarkMagician, null);
        var setGaze = hidden.Backrow(Id.GazeOfTimaeus, 0);
        hidden.duel.Turn = 4;
        hidden.duel.Player = 1;
        hidden.ai.OnNewTurn();
        hidden.ai.OnNewPhase();
        for (int i = 0; i < 2; i++)
        {
            var unknown = Card(0, CardLocation.MonsterZone, 1);
            unknown.Position = (int)CardPosition.FaceDownDefence;
            unknown.Sequence = i;
            hidden.duel.Fields[1].MonsterZone[i] = unknown;
        }
        Check(hidden.ai.OnSelectChain(new[] { setGaze }, new[] { setGaze.Id * 16 }, new[] { false }) == 0,
            "Two unknown defenders do not establish that all attackers are weaker Normals");

        var test = Hand(deck, 88570004, Id.GazeOfTimaeus, Id.SolemnStrike);
        var servant = test.FieldMonster(test.bot.Hand[0], 0);
        typeof(ClientCard).GetProperty("Alias").SetValue(servant, Id.DarkMagician, null);
        var sp = test.Extra(Id.LittleKnight);
        test.bot.ExtraDeck.Remove(sp);
        test.FieldMonster(sp, 5);
        var gaze = test.bot.SpellZone[0] = test.bot.Hand[0];
        test.bot.Hand.Remove(gaze);
        gaze.Location = CardLocation.SpellZone;
        gaze.Position = (int)CardPosition.FaceDownDefence;
        var enemy = test.duel.Fields[1];
        enemy.LifePoints = 3900;
        enemy.MonsterZone[0] = PublicMonster(69247929, 1, 2000); // Gene-Warped Warwolf
        test.duel.Turn = 4;
        test.duel.Player = 1;
        test.ai.OnNewTurn();
        foreach (DuelPhase phase in new[] { DuelPhase.Main1, DuelPhase.BattleStart, DuelPhase.End })
        {
            test.duel.Phase = phase;
            test.ai.OnNewPhase();
            Check(test.ai.OnSelectChain(new[] { gaze }, new[] { gaze.Id * 16 }, new[] { false }) == -1,
                "Keep Pharaoh against a weaker monster during " + phase);
        }
        test.duel.Turn++;
        test.duel.Player = 0;
        test.duel.Phase = DuelPhase.Main1;
        test.ai.OnNewTurn();
        test.ai.OnNewPhase();
        var main = test.Offered(null, gaze);
        main.CanBattlePhase = true;
        Check(test.ai.OnSelectIdleCmd(main).Action == Action.ToBattlePhase,
            "Keep Pharaoh instead of spending Gaze before a safe attack");
        // At 2600 the extra 500 ATK from Gaze changes the result.
        enemy.LifePoints = 2600;
        main = test.Offered(null, gaze);
        main.CanBattlePhase = true;
        Check(test.ai.OnSelectIdleCmd(main).Action == Action.Activate,
            "At exact lethal take the larger attacker");
        test.duel.Turn++;
        test.duel.Player = 1;
        test.duel.Phase = DuelPhase.Main1;
        enemy.MonsterZone[0] = Card(0, CardLocation.MonsterZone, 1);
        enemy.MonsterZone[0].Position = (int)CardPosition.FaceDownDefence;
        test.ai.OnNewTurn();
        test.ai.OnNewPhase();
        Check(test.ai.OnSelectChain(new[] { gaze }, new[] { gaze.Id * 16 }, new[] { false }) == -1,
            "Keep Pharaoh against one unknown face-down monster");
        test.duel.Phase = DuelPhase.BattleStart;
        enemy.MonsterZone[0] = PublicMonster(6631034, 1, 2600); // Frostosaurus
        test.ai.OnNewPhase();
        Check(test.ai.OnSelectChain(new[] { gaze }, new[] { gaze.Id * 16 }, new[] { false }) == 0,
            "Fuse in time to defend against a stronger monster");
        test.Chain(gaze);
        Check(test.Select(HintMsg.ToDeck, servant) == servant, "Use only the threatened Pharaoh");
        test.Finish();
    }

    private static void InterruptedDraw(Deck deck)
    {
        foreach (bool removeTarget in new[] { false, true })
        {
            var test = Hand(deck, Id.SoulServant, Id.DarkMagician, Id.GazeOfTimaeus, Id.AshBlossom);
            var soul = test.bot.Hand[0];
            var dm = test.bot.Hand[1];
            var gaze = test.bot.Hand[2];
            test.bot.Hand.Remove(soul);
            test.bot.Hand.Remove(dm);
            soul.Location = dm.Location = CardLocation.Grave;
            test.bot.Graveyard.Add(soul);
            test.bot.Graveyard.Add(dm);
            test.duel.Turn = 5;
            test.ai.OnNewTurn();
            test.ai.OnNewPhase();
            test.Planned(test.Offered(null, soul, gaze), Action.Activate, 0,
                "Use the graveyard draw before Gaze shuffles away the only name");
            test.Chain(soul, 1);
            test.bot.Graveyard.Remove(soul);
            soul.Location = CardLocation.Removed;
            test.bot.Banished.Add(soul);
            test.ai.OnMove(soul, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
            test.Chain(Card(removeTarget ? 24508238 : Id.AshBlossom, CardLocation.Hand, 1)); // D.D. Crow or Ash
            test.duel.SolvingChainIndex = 2;
            if (removeTarget)
            {
                test.bot.Graveyard.Remove(dm);
                dm.Location = CardLocation.Removed;
                test.bot.Banished.Add(dm);
                test.ai.OnMove(dm, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
            }
            test.ai.OnChainSolved(2);
            test.Finish(!removeTarget);
            Check(test.Prediction() == null && !test.ai.HaveSelectedCards() && test.bot.Hand.Count == 2,
                "The paid cost stays banished and a stopped draw adds nothing");
            if (removeTarget)
            {
                Check(!test.ai.OnSelectEffectYn(gaze, gaze.Id * 16),
                    "A lost graveyard name cannot support a follow-up fusion");
                continue;
            }
            test.Planned(test.Offered(null, gaze), Action.Activate, 0,
                "After Ash use the surviving graveyard name");
            test.Chain(gaze);
            Check(test.Select(HintMsg.ToDeck, dm) == dm && test.bot.Banished.Contains(soul),
                "Use the surviving target without restoring the paid cost");
        }
    }

    private static void InterruptionWindows(Deck deck)
    {
        var test = Hand(deck, Id.MagiciansRod, 41350418, Id.SolemnStrike, Id.SolemnStrike, Id.WindwitchIceBell);
        var rod = test.bot.Hand[0];
        var curtain = test.bot.Hand[1];
        test.Planned(test.Offered(rod, curtain), Action.Summon, 0, "Rod before hard-drawn Curtain");
        test.duel.LastSummonPlayer = 0;
        test.ai.OnSummoning();
        test.FieldMonster(rod, 0);
        test.Chain(rod);
        test.Chain(Card(10045474, CardLocation.SpellZone, 1)); // Infinite Impermanence
        test.duel.SolvingChainIndex = 2;
        test.ai.OnHintZone(1, 0x800);
        typeof(ClientCard).GetProperty("Disabled").SetValue(rod, 1, null);
        test.ai.OnChainSolved(2);
        test.Finish(true);
        test.Planned(test.Offered(null, curtain), Action.Activate, 0, "Use Curtain after Impermanence");
        Check(test.ai.OnSelectPlace(curtain.RawId, 1, 0x300u) == 0x100u,
            "Avoid the mirrored negated column");
        test.duel.Turn++;
        test.duel.Player = 1;
        test.ai.OnNewTurn();
        Check(test.ai.OnSelectPlace(Id.GazeOfTimaeus, 1, 0x300u) == 0x200u,
            "The column restriction expires next turn");

        var fifth = Hand(deck, Id.AshBlossom, Id.SoulServant);
        var dragoon = fifth.Extra(Id.RedEyesDarkDragoon);
        fifth.bot.ExtraDeck.Remove(dragoon);
        fifth.FieldMonster(dragoon, 0);
        var nibiru = Card(27204311, CardLocation.Hand, 1);
        fifth.Chain(nibiru);
        Check(fifth.ai.OnSelectChain(new[] { dragoon }, new[] { dragoon.Id * 16 + 1 }, new[] { false }) == 0,
            "A live Dragoon answers Nibiru");
        fifth.Chain(dragoon, 1);
        var discard = fifth.Select(HintMsg.Discard, fifth.bot.Hand[0], fifth.bot.Hand[1]);
        Check(discard.Id == Id.SoulServant, "Preserve Ash and pay with Soul Servant");
        fifth.bot.Hand.Remove(discard);
        discard.Location = CardLocation.Grave;
        fifth.bot.Graveyard.Add(discard);
        fifth.duel.SolvingChainIndex = 2;
        fifth.ai.OnChainSolved(2);
        fifth.Finish(true);
        Check(!fifth.ai.HaveSelectedCards() && fifth.bot.Graveyard.Contains(discard),
            "No discard preference survives the Nibiru chain");
    }

    private static void SoulSearch(Deck deck)
    {
        foreach (string condition in new[] { "ready", "Droll", "no backrow", "no target" })
        {
            var test = Hand(deck, Id.EternalSoul);
            var soul = test.bot.SpellZone[0] = test.bot.Hand[0];
            test.bot.Hand.Remove(soul);
            soul.Location = CardLocation.SpellZone;
            soul.Position = (int)CardPosition.FaceDownDefence;
            test.duel.Turn = 2;
            test.duel.Player = 1;
            test.duel.Phase = DuelPhase.End;
            test.ai.OnNewTurn();
            test.ai.OnNewPhase();
            if (condition != "no backrow")
                for (int i = 0; i < 2; i++)
                {
                    var set = test.duel.Fields[1].SpellZone[i] = Card(0, CardLocation.SpellZone, 1);
                    set.Position = (int)CardPosition.FaceDownDefence;
                }
            if (condition == "Droll")
            {
                test.Chain(Card(Id.LockBird, CardLocation.Hand, 1));
                test.Finish();
            }
            if (condition == "no target")
                test.bot.SetInitialDeck(deck.Cards.Where(c => c.Id != Id.DarkMagicAttack));
            int response = test.ai.OnSelectChain(new[] { soul }, new[] { 0 }, new[] { false });
            Check(response == (condition == "ready" ? 0 : -1), "Opposing End Phase Soul search, " + condition);
            if (condition != "ready")
                continue;
            soul.Position = (int)CardPosition.FaceUpAttack;
            test.Chain(soul);
            test.Finish();
            Check(test.ai.OnSelectEffectYn(soul, 0), "Use the face-up effect after flipping Soul");
            test.Chain(soul);
            Check(test.ai.OnSelectOption(new[] { soul.Id * 16 + 2 }) == 0, "Take the offered search mode");
            test.duel.SolvingChainIndex = 1;
            var attack = Card(Id.DarkMagicAttack);
            Check(test.Select(HintMsg.AddToHand, attack) == attack, "Find Dark Magic Attack for the next turn");
            test.Finish();
        }
    }

    private static void EmergencyDefense(Deck deck)
    {
        foreach (int life in new[] { 600, 5000, 5001 })
        foreach (bool ash in new[] { false, true })
        {
            var test = ash
                ? Hand(deck, Id.DarkMagician, Id.WindwitchSnowBell, Id.GazeOfTimaeus, Id.AshBlossom)
                : Hand(deck, Id.DarkMagician, Id.WindwitchSnowBell, Id.GazeOfTimaeus);
            test.duel.Turn = 5;
            test.bot.LifePoints = life;
            var enemy = test.duel.Fields[1];
            enemy.LifePoints = 9000;
            enemy.MonsterZone[1] = PublicMonster(10443957, 1, 2300);
            enemy.MonsterZone[2] = PublicMonster(10443957, 1, 2700);
            test.ai.OnNewTurn();
            test.ai.OnNewPhase();
            var main = test.Offered(null);
            main.CanBattlePhase = true;
            if (ash)
                main.MonsterSetableCards.Add(test.bot.Hand[3]);
            var snow = test.bot.Hand[1];
            snow.ActionIndex[(int)Action.SetMonster] = main.MonsterSetableCards.Count;
            main.SummonableCards.Add(snow);
            main.MonsterSetableCards.Add(snow);
            main.SpellSetableCards.Add(test.bot.Hand[2]);
            var response = test.ai.OnSelectIdleCmd(main);
            string label = "Two public attackers, " + life + " LP, spare Ash " + ash;
            if (life <= 5000)
                Check(response.Action == Action.SetMonster && response.Index == (ash ? 1 : 0),
                    label + " set Snow Bell before passing");
            else
                Check(response.Action != Action.SetMonster, label + " avoid a speculative set");
            Check(!test.ai.HaveSelectedCards(), label + " no queued selection");
        }
    }

    private void ToGrave(ClientCard card)
    {
        bot.Hand.Remove(card);
        bot.ExtraDeck.Remove(card);
        card.LastLocation = card.Location;
        card.Location = CardLocation.Grave;
        bot.Graveyard.Add(card);
        ai.OnMove(card, 0, (int)card.LastLocation, 0, (int)CardLocation.Grave);
    }

    private static void ExhaustedWindwitch(Deck deck)
    {
        var test = Hand(deck, Id.DarkMagicAttack, Id.WindwitchIceBell, Id.WindwitchGlassBell,
            Id.WindwitchIceBell, Id.WindwitchSnowBell, Id.AshBlossom, Id.SoulServant, Id.DarkMagicalCircle,
            Id.EternalSoul, Id.WindwitchGlassBell, Id.UpstartGoblin);
        foreach (var used in test.bot.Hand.Skip(2).ToList())
            test.ToGrave(used);
        test.ToGrave(test.Extra(Id.WindwitchWinterBell));
        test.ToGrave(test.Extra(Id.CrystalWingSynchroDragon));
        test.duel.Turn = 5;
        test.bot.LifePoints = 5300;
        test.duel.Fields[1].LifePoints = 4000;
        test.duel.Fields[1].MonsterZone[0] = PublicMonster(10443957, 1, 2500);
        test.ai.OnNewTurn();
        test.ai.OnNewPhase();
        var ice = test.bot.Hand[1];
        var main = test.Offered(ice, ice);
        main.CanBattlePhase = true;
        main.MonsterSetableCards.Add(ice);
        main.SpellSetableCards.Add(test.bot.Hand[0]);
        Check(!test.bot.HasInDeck(Id.WindwitchIceBell, Id.WindwitchGlassBell, Id.WindwitchSnowBell),
            "No remaining recruit after the Windwitch line was spent");
        Check(test.ai.OnSelectIdleCmd(main).Action == Action.SetMonster,
            "Set the exhausted Ice Bell as a blocker against Infinity");
    }

    private static void PlayThroughMaxx(Deck deck)
    {
        var locked = Hand(deck, Id.LllusionMagic, Id.MagiciansRod, Id.WindwitchIceBell,
            Id.GazeOfTimaeus, Id.MagicianNavigation, Id.UpstartGoblin);
        locked.ToGrave(locked.bot.Hand[5]);
        locked.duel.Turn = 2;
        var enemy = locked.duel.Fields[1];
        enemy.MonsterZone[0] = PublicMonster(15291624, 1, 2600); // Thunder Dragon Colossus
        enemy.MonsterZone[2] = PublicMonster(7894706, 1, 5000);
        enemy.MonsterZone[6] = PublicMonster(Id.LittleKnight, 1, 1600);
        for (int i = 3; i <= 4; i++)
        {
            var martyr = enemy.MonsterZone[i] = Card(59138498, CardLocation.MonsterZone, 1);
            martyr.Position = (int)CardPosition.FaceUpDefence;
        }
        for (int i = 0; i < 3; i++)
            enemy.SpellZone[i] = Card(86132414, CardLocation.SpellZone, 1);
        enemy.SpellZone[5] = Card(65861210, CardLocation.SpellZone, 1);
        locked.ai.OnNewTurn();
        locked.ai.OnNewPhase();
        locked.Chain(Card(Id.MaxxC, CardLocation.Hand, 1));
        locked.Finish();
        var rod = locked.bot.Hand[1];
        var ice = locked.bot.Hand[2];
        var main = locked.Offered(rod, ice);
        main.CanBattlePhase = true;
        main.SummonableCards.Add(ice);
        main.MonsterSetableCards.Add(rod);
        main.MonsterSetableCards.Add(ice);
        foreach (var card in locked.bot.Hand.Where(c => c.IsSpell() || c.IsTrap()))
            main.SpellSetableCards.Add(card);
        locked.Planned(main, Action.Activate, 0, "Take Ice against a lethal board even when Colossus blocks Rod");
        locked.Chain(ice);
        locked.duel.SolvingChainIndex = 1;
        locked.FieldMonster(ice, 0);
        Check(locked.ai.OnSelectYesNo(ice.Id * 16 + 1), "Accept the optional summon");
        var glass = Card(Id.WindwitchGlassBell);
        Check(locked.Select(HintMsg.SpSummon, Card(Id.WindwitchSnowBell), glass) == glass,
            "Recruit Glass for the level seven line");
        locked.FieldMonster(glass, 1);
        locked.Finish();
        Check(!locked.ai.OnSelectEffectYn(glass, glass.Id * 16), "Do not search through Colossus");
        main = locked.Offered(rod);
        main.CanBattlePhase = true;
        main.SpecialSummonableCards.Add(locked.Extra(Id.ClearWingFastDragon));
        locked.Planned(main, Action.SpSummon, 0, "Finish with Clear Wing Fast Dragon without a Snow Bell");

        var interrupted = Hand(deck, Id.MagicianNavigation, Id.MagicianNavigation, Id.WindwitchIceBell,
            Id.ApprenticeLllusionMagician, Id.AshBlossom, Id.MagiciansRod);
        interrupted.ToGrave(interrupted.bot.Hand[5]);
        interrupted.ToGrave(interrupted.bot.Hand[4]);
        interrupted.duel.Turn = 3;
        interrupted.bot.LifePoints = 1000;
        enemy = interrupted.duel.Fields[1];
        var baronne = enemy.MonsterZone[0] = PublicMonster(84815190, 1, 3000);
        enemy.MonsterZone[1] = PublicMonster(69248256, 1, 2800);
        interrupted.ai.OnNewTurn();
        interrupted.ai.OnNewPhase();
        interrupted.Chain(Card(Id.MaxxC, CardLocation.Hand, 1));
        interrupted.Finish();
        var first = interrupted.bot.Hand[0];
        var second = interrupted.bot.Hand[1];
        ice = interrupted.bot.Hand[2];
        var apprentice = interrupted.bot.Hand[3];
        main = interrupted.Offered(ice, ice);
        main.CanBattlePhase = true;
        main.SpecialSummonableCards.Add(apprentice);
        main.MonsterSetableCards.Add(ice);
        main.SpellSetableCards.Add(first);
        main.SpellSetableCards.Add(second);
        interrupted.Planned(main, Action.Activate, 0, "At 1000 LP try Ice before spending Apprentice");
        interrupted.Chain(ice);
        interrupted.Chain(baronne, 1);
        interrupted.duel.SolvingChainIndex = 2;
        interrupted.ToGrave(ice);
        interrupted.ai.OnChainSolved(2);
        interrupted.Finish(true);
        main = interrupted.Offered(null);
        main.CanBattlePhase = true;
        main.SpecialSummonableCards.Add(apprentice);
        main.SpellSetableCards.Add(first);
        main.SpellSetableCards.Add(second);
        interrupted.Planned(main, Action.SpSummon, 0, "After Baronne, Apprentice can rebuild a defense");
        var cost = interrupted.Select(HintMsg.Discard, first, second);
        interrupted.ToGrave(cost);
        var position = interrupted.ai.OnSelectPosition(apprentice.Id,
            new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence });
        Check(position == CardPosition.FaceUpDefence, "Defend against both larger attackers");
        interrupted.FieldMonster(apprentice, 0);
        apprentice.Position = (int)position;
        Check(interrupted.ai.OnSelectEffectYn(apprentice, apprentice.Id * 16), "Search a vanilla for Navigation");
        interrupted.Chain(apprentice);
        interrupted.duel.SolvingChainIndex = 1;
        var dm = interrupted.Select(HintMsg.AddToHand, Card(Id.DarkMagician));
        dm.Location = CardLocation.Hand;
        interrupted.bot.Hand.Add(dm);
        interrupted.Finish();
        main = interrupted.Offered(null);
        main.SpellSetableCards.Add(cost == first ? second : first);
        Check(interrupted.ai.OnSelectIdleCmd(main).Action == Action.SetSpell,
            "Set the remaining Navigation to defend on the next turn");
    }

    private static void PreserveResponses(Deck deck)
    {
        foreach (bool drawGaze in new[] { false, true })
        {
            var test = Hand(deck, 41350418, Id.DarkMagician, Id.GazeOfTimaeus, Id.MagiciansRod,
                Id.WindwitchIceBell, Id.SolemnStrike, Id.SolemnStrike,
                drawGaze ? Id.GazeOfTimaeus : Id.SoulServant);
            var curtain = test.bot.Hand[0];
            var dm = test.bot.Hand[1];
            var reserve = test.bot.Hand[2];
            var rod = test.bot.Hand[3];
            var spell = test.bot.Hand[7];
            test.Chain(Card(Id.MaxxC, CardLocation.Hand, 1));
            test.Finish();
            test.Chain(curtain);
            test.FieldMonster(dm, 0);
            test.Finish();
            test.ToGrave(curtain);
            test.bot.Hand.Remove(reserve);
            reserve.Location = CardLocation.SpellZone;
            reserve.Position = (int)CardPosition.FaceDownDefence;
            test.bot.SpellZone[0] = reserve;
            test.duel.LastSummonPlayer = 0;
            test.ai.OnSummoning();
            test.FieldMonster(rod, 1);
            var main = test.Offered(null, spell);
            main.SpecialSummonableCards.Add(test.Extra(Id.DarkMagicianOfDestruction));
            main.SpecialSummonableCards.Add(test.Extra(Id.Masquerena));
            main.SpellSetableCards.Add(test.bot.Hand[1]);
            if (drawGaze)
            {
                Check(test.ai.OnSelectIdleCmd(main).Action == Action.SetSpell && !test.ai.HaveSelectedCards(),
                    "A second Gaze in hand does not undo the protected stop");
                continue;
            }
            test.Planned(main, Action.Activate, 0, "Stack the follow-up with Gaze already set");
            test.Chain(spell);
            test.duel.SolvingChainIndex = 1;
            var fresh = Card(41350418);
            Check(test.Select(spell.Id * 16 + 2, Card(Id.GazeOfTimaeus), Card(88570004), fresh) == fresh,
                "Prepare next turn's Curtain instead of another Gaze");
            test.Finish();
        }

        foreach (bool live in new[] { false, true })
        {
            var test = Hand(deck, Id.SolemnStrike, Id.SolemnStrike);
            var set = test.bot.SpellZone[0] = test.bot.Hand[0];
            test.bot.Hand.Remove(set);
            set.Location = CardLocation.SpellZone;
            set.Position = (int)CardPosition.FaceDownDefence;
            if (live)
            {
                var dragoon = test.Extra(Id.RedEyesDarkDragoon);
                test.bot.ExtraDeck.Remove(dragoon);
                test.FieldMonster(dragoon, 0);
            }
            var main = test.Offered(null);
            main.SpellSetableCards.Add(test.bot.Hand[0]);
            Check(test.ai.OnSelectIdleCmd(main).Action == (live ? Action.ToEndPhase : Action.SetSpell),
                "Keep a final Strike as discard only for a live Dragoon");
        }
    }


    private ClientCard Backrow(int id, int zone, bool active = false)
    {
        var card = bot.Hand.First(c => c.IsCode(id));
        bot.Hand.Remove(card);
        bot.SpellZone[zone] = card;
        card.Sequence = zone;
        card.Location = CardLocation.SpellZone;
        card.Position = (int)(active ? CardPosition.FaceUpAttack : CardPosition.FaceDownDefence);
        return card;
    }

    private static void ApprenticeRecovery(Deck deck)
    {
        // T7. Setting Navigation now would strand the only discard.
        var test = Hand(deck, Id.ApprenticeLllusionMagician, Id.MagicianNavigation,
            Id.LllusionMagic, Id.DarkMagicalCircle, Id.EternalSoul);
        var apprentice = test.bot.Hand[0];
        var nav = test.bot.Hand[1];
        test.Backrow(Id.LllusionMagic, 0);
        test.Backrow(Id.DarkMagicalCircle, 1, true);
        var soul = test.Backrow(Id.EternalSoul, 3);
        test.bot.LifePoints = 7600;
        var enemy = test.duel.Fields[1];
        enemy.LifePoints = 4000;
        enemy.MonsterZone[0] = PublicMonster(23893227, 1, 400); // Cyber Dragon Core
        test.duel.Turn = 7;
        test.ai.OnNewTurn();
        test.ai.OnNewPhase();
        var main = test.Offered(null, soul);
        main.ActivableDescs[0] = 0;
        main.CanBattlePhase = true;
        main.SpecialSummonableCards.Add(apprentice);
        main.SpellSetableCards.Add(nav);
        Check(test.ai.OnSelectIdleCmd(main).Action == Action.SpSummon,
            "Recover with Apprentice before setting the only discard");
        Check(test.Select(HintMsg.Discard, nav) == nav, "Pay with the spare Navigation");
        test.ToGrave(nav);
        Check(test.ai.OnSelectPosition(apprentice.Id, new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence })
            == CardPosition.FaceUpAttack, "Attack with Apprentice into the weaker Core");
        test.FieldMonster(apprentice, 0);
        Check(test.ai.OnSelectEffectYn(apprentice, apprentice.Id * 16), "Search the name for Eternal Soul");
        test.Chain(apprentice);
        test.duel.SolvingChainIndex = 1;
        var dm = test.Select(HintMsg.AddToHand, Card(Id.DarkMagician));
        dm.Location = CardLocation.Hand;
        test.bot.Hand.Add(dm);
        test.Finish();
        main = test.Offered(null, soul);
        main.ActivableDescs[0] = 0;
        main.CanBattlePhase = true;
        Check(test.ai.OnSelectIdleCmd(main).Action == Action.Activate, "Use Eternal Soul before battle");
        test.Chain(soul);
        test.duel.SolvingChainIndex = 1;
        Check(test.Select(HintMsg.SpSummon, dm) == dm, "The searched name delivers the second attacker");
        test.Finish();
    }

    private static void ApprenticeUnderMaxx(Deck deck)
    {
        var test = Hand(deck, Id.ApprenticeLllusionMagician, Id.MagicianNavigation, Id.DarkMagicAttack,
            Id.WindwitchIceBell, Id.GazeOfTimaeus);
        var apprentice = test.bot.Hand[0];
        var nav = test.bot.Hand[1];
        var attack = test.bot.Hand[2];
        var ice = test.bot.Hand[3];
        var gaze = test.bot.Hand[4];
        test.Chain(Card(Id.MaxxC, CardLocation.Hand, 1));
        test.Finish();
        var main = test.Offered(ice, ice);
        main.SpecialSummonableCards.Add(apprentice);
        main.MonsterSetableCards.Add(ice);
        main.SpellSetableCards.Add(nav);
        main.SpellSetableCards.Add(attack);
        main.SpellSetableCards.Add(gaze);
        Check(test.ai.OnSelectIdleCmd(main).Action == Action.SpSummon,
            "Under Maxx use one Apprentice to make Navigation live");
        Check(test.Select(HintMsg.Discard, nav, gaze, ice, attack) == attack,
            "Pay Dark Magic Attack and preserve both responses");
        test.ToGrave(attack);
        test.FieldMonster(apprentice, 0);
        Check(test.ai.OnSelectEffectYn(apprentice, apprentice.Id * 16), "Secure the Navigation name");
        test.Chain(apprentice);
        test.duel.SolvingChainIndex = 1;
        var dm = test.Select(HintMsg.AddToHand, Card(Id.DarkMagician));
        dm.Location = CardLocation.Hand;
        test.bot.Hand.Add(dm);
        test.Finish();
        main = test.Offered(ice);
        main.MonsterSetableCards.Add(ice);
        main.SpellSetableCards.Add(nav);
        main.SpellSetableCards.Add(gaze);
        Check(test.ai.OnSelectIdleCmd(main).Action == Action.SetSpell,
            "After the search set a response instead of taking another taxed summon");
    }

    private static void ReserveSecondDiscard(Deck deck)
    {
        foreach (string state in new[] { "hold", "spare", "no Gaze", "no Dragoon" })
        {
            var test = Hand(deck, Id.LllusionMagic, Id.WindwitchIceBell, 88570004, Id.GazeOfTimaeus, Id.EternalSoul);
            var illusion = test.bot.Hand[0];
            var ice = test.bot.Hand[1];
            var servant = test.FieldMonster(test.bot.Hand[2], 0);
            typeof(ClientCard).GetProperty("Alias").SetValue(servant, Id.DarkMagician, null);
            var dragoon = test.Extra(Id.RedEyesDarkDragoon);
            test.bot.ExtraDeck.Remove(dragoon);
            test.FieldMonster(dragoon, 1);
            test.Backrow(Id.EternalSoul, 2);
            if (state == "no Gaze")
                test.ToGrave(test.bot.Hand.First(c => c.IsCode(Id.GazeOfTimaeus)));
            else
                test.Backrow(Id.GazeOfTimaeus, 0);
            if (state == "no Dragoon")
                test.bot.ExtraDeck.Remove(test.Extra(Id.RedEyesDarkDragoon));
            if (state == "spare")
                test.bot.Hand.Add(Card(Id.WindwitchGlassBell, CardLocation.Hand));
            var main = test.Offered(ice, illusion);
            main.ActivableDescs[0] = 0;
            main.MonsterSetableCards.Add(ice);
            main.SpellSetableCards.Add(illusion);
            Check(test.ai.OnSelectIdleCmd(main).Action == (state == "hold" ? Action.ToEndPhase : Action.SetSpell),
                "Keep two discards when both Dragoons can answer, " + state);
        }
    }

    private static void ExposedServant(Deck deck)
    {
        foreach (string state in new[] { "targeted", "safe", "starter" })
        {
            var test = Hand(deck, Id.SoulServant, state == "starter" ? Id.MagiciansRod : Id.WindwitchIceBell);
            var soul = test.Backrow(Id.SoulServant, 1);
            test.duel.Turn = 2;
            test.duel.Player = 1;
            test.ai.OnNewTurn();
            test.ai.OnNewPhase();
            // Core searches without targeting. Rampage targets the set Quick-Play.
            var source = state == "safe" ? PublicMonster(23893227, 1, 400) : PublicMonster(84058253, 1, 2100);
            test.duel.Fields[1].MonsterZone[0] = source;
            test.Chain(source);
            if (state != "safe")
                test.duel.ChainTargets.Add(soul);
            int index = test.ai.OnSelectChain(new[] { soul }, new[] { 0 }, new[] { false });
            Check(index == (state == "targeted" ? 0 : -1), "Soul Servant before opposing End Phase, " + state);
            if (index != 0)
                continue;
            test.Chain(soul);
            test.duel.SolvingChainIndex = 2;
            var curtain = Card(41350418);
            Check(test.Select(soul.Id * 16 + 2, Card(Id.GazeOfTimaeus), curtain) == curtain,
                "Save the next natural draw with Curtain");
            test.ai.OnChainSolved(2);
            test.Finish();
        }
    }

    private static void ChaosReturn(Deck deck)
    {
        var variant = AzaminaList(deck);
        foreach (bool rodFirst in new[] { true, false })
        {
            var test = Hand(variant, Id.IllusionOfChaos, 41350418, Id.AshBlossom, Id.SolemnStrike, Id.SolemnStrike);
            var chaos = test.bot.Hand[0];
            var curtain = test.bot.Hand[1];
            var ash = test.bot.Hand[2];
            var strike = test.bot.Hand[3];
            var other = test.bot.Hand[4];
            var main = test.Offered(null, chaos);
            test.Planned(main, Action.Activate, 0, "Illusion of Chaos finds Rod in the Azamina list");
            test.Chain(chaos);
            test.duel.SolvingChainIndex = 1;
            var rod = Card(Id.MagiciansRod);
            Check(test.Select(HintMsg.AddToHand, Card(Id.MagiciansSouls), rod) == rod, "Search Rod before returning a card");
            // A hand shuffle can replace the identities at the original positions.
            chaos.SetId(rodFirst ? Id.MagiciansRod : Id.AshBlossom);
            if (!rodFirst)
                ash.SetId(Id.IllusionOfChaos);
            var moved = Card(rodFirst ? Id.IllusionOfChaos : Id.MagiciansRod, CardLocation.Hand);
            test.bot.Hand.Add(moved);
            rod = rodFirst ? chaos : moved;
            var expected = rodFirst ? ash : chaos;
            var returned = rodFirst ? moved : ash;
            var offered = rodFirst ? new[] { rod, curtain, other, returned, expected, strike }
                : new[] { strike, curtain, other, returned, expected, rod };
            Check(test.Select(507, offered) == expected, "Return the planned card with Rod first " + rodFirst);
            test.Finish();
        }
    }

    private static void EvadeChains(Deck deck)
    {
        foreach (bool offered in new[] { false, true })
        {
            var test = Hand(deck, 88570004, Id.GazeOfTimaeus, Id.WindwitchIceBell, Id.LllusionMagic);
            var servant = test.FieldMonster(test.bot.Hand[0], 0);
            typeof(ClientCard).GetProperty("Alias").SetValue(servant, Id.DarkMagician, null);
            var gaze = test.Backrow(Id.GazeOfTimaeus, 0);
            var dragoon = test.Extra(Id.RedEyesDarkDragoon);
            test.bot.ExtraDeck.Remove(dragoon);
            test.FieldMonster(dragoon, 1);
            test.duel.Turn = 2;
            test.duel.Player = 1;
            test.ai.OnNewTurn();
            test.ai.OnNewPhase();
            var chains = Card(92936364, CardLocation.SpellZone, 1);
            test.duel.Fields[1].SpellZone[0] = chains;
            test.Chain(chains);
            test.duel.ChainTargets.Add(servant);
            var cards = offered ? new[] { dragoon, gaze } : new[] { dragoon };
            var descriptions = offered ? new[] { dragoon.Id * 16 + 1, gaze.Id * 16 } : new[] { dragoon.Id * 16 + 1 };
            int index = test.ai.OnSelectChain(cards, descriptions, new bool[cards.Length]);
            Check(index == (offered ? 1 : 0), "Evade Chains only with an actual Gaze offer " + offered);
            if (!offered || index != 1)
                continue;
            test.Chain(gaze);
            Check(test.Select(HintMsg.ToDeck, servant) == servant, "Gaze removes the only Chains target");
            test.duel.SolvingChainIndex = 2;
            var second = test.Extra(Id.RedEyesDarkDragoon);
            Check(test.Select(HintMsg.SpSummon, test.Extra(Id.DarkMagicianTheDragonKnight), second) == second,
                "Preserve the first Dragoon and add the second");
        }
    }

    private static void AzaminaGraveLock(Deck deck)
    {
        var variant = AzaminaList(deck);
        foreach (bool disabled in new[] { false, true })
        foreach (int id in new[] { Id.Protectcode, Id.FirewallDragon, Id.Hallowed, Id.CharmerQuartet })
        {
            var test = id == Id.CharmerQuartet ? Hand(variant, Id.MagiciansSouls)
                : Hand(variant, Id.Morrian, Id.Hallowed, Id.Diabellstar);
            if (id == Id.CharmerQuartet)
            {
                var quartet = test.Extra(Id.CharmerQuartet);
                test.bot.ExtraDeck.Remove(quartet);
                test.FieldMonster(quartet, 5);
                test.ToGrave(test.Extra(Id.MuRcielago));
                test.ToGrave(test.bot.Hand[0]);
            }
            else if (id == Id.Hallowed)
            {
                test.ToGrave(test.bot.Hand[1]);
                test.ToGrave(test.Extra(Id.MuRcielago));
            }
            else
            {
                var firewall = test.Extra(Id.FirewallDragon);
                test.bot.ExtraDeck.Remove(firewall);
                test.FieldMonster(firewall, 5);
                var talker = test.Extra(Id.Protectcode);
                test.ToGrave(talker);
                if (id == Id.Protectcode)
                {
                    test.ToGrave(test.Extra(Id.CrossSheep));
                    test.ToGrave(test.Extra(Id.Artemis));
                }
                else
                {
                    test.ToGrave(test.bot.Hand[2]);
                    test.Chain(talker);
                    test.bot.Graveyard.Remove(talker);
                    test.FieldMonster(talker, 1);
                    test.Finish();
                }
            }
            var valley = test.duel.Fields[1].SpellZone[5] = Card(47355498, CardLocation.SpellZone, 1);
            valley.Sequence = 5;
            if (disabled)
                typeof(ClientCard).GetProperty("Disabled").SetValue(valley, 1, null);
            test.Offered(null);
            // Inspect the projected steps without fabricating a blocked engine offer.
            var type = test.ai.Executor.GetType();
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic;
            object position = type.GetMethod("Capture", flags | System.Reflection.BindingFlags.Instance)
                .Invoke(test.ai.Executor, null);
            var steps = (System.Collections.IEnumerable)type.GetMethod("AzaminaSteps",
                flags | System.Reflection.BindingFlags.Static).Invoke(null, new[] { position });
            bool available = steps.Cast<object>().Any(step => (int)step.GetType().GetField("Source").GetValue(step) == -id);
            Check(available == disabled, "Necrovalley gates the projected grave effect " + id + ", disabled " + disabled);
        }
    }


    private static void ApprenticeBeforeGlass(Deck deck)
    {
        // T1. Glass and Ash are both normal summons, but Apprentice makes
        // the in-hand Gaze live without a WIND restriction.
        var test = Hand(deck, Id.AshBlossom, Id.ApprenticeLllusionMagician, Id.GazeOfTimaeus,
            Id.DarkMagician, Id.WindwitchGlassBell);
        var ash = test.bot.Hand[0];
        var apprentice = test.bot.Hand[1];
        var gaze = test.bot.Hand[2];
        var vanilla = test.bot.Hand[3];
        var glass = test.bot.Hand[4];
        var main = test.Offered(ash);
        main.SummonableCards.Add(glass);
        main.SpecialSummonableCards.Add(apprentice);
        main.MonsterSetableCards.Add(ash);
        main.MonsterSetableCards.Add(glass);
        main.SpellSetableCards.Add(gaze);
        var action = test.ai.OnSelectIdleCmd(main).Action;
        Check(action == Action.SpSummon, "Use Apprentice before Glass Bell restricts summons");
        if (action != Action.SpSummon)
            return;
        Check(test.Select(HintMsg.Discard, ash, gaze, glass, vanilla) == vanilla,
            "Pay Dark Magician to provide the Gaze material");
        test.ToGrave(vanilla);
        test.FieldMonster(apprentice, 2);
        Check(test.ai.OnSelectEffectYn(apprentice, apprentice.Id * 16), "Recover a copy of Dark Magician");
        test.Chain(apprentice);
        test.duel.SolvingChainIndex = 1;
        var found = test.Select(HintMsg.AddToHand, Card(Id.DarkMagician));
        found.Location = CardLocation.Hand;
        test.bot.Hand.Add(found);
        test.Finish();
        main = test.Offered(ash, gaze);
        main.SummonableCards.Add(glass);
        main.MonsterSetableCards.Add(ash);
        main.MonsterSetableCards.Add(glass);
        main.SpellSetableCards.Add(gaze);
        Check(test.ai.OnSelectIdleCmd(main).Action == Action.Activate, "Fuse before committing Glass Bell");
        test.Chain(gaze);
        Check(test.Select(HintMsg.ToDeck, vanilla) == vanilla, "Use the discarded Dark Magician");
        test.duel.SolvingChainIndex = 1;
        var dragoon = test.Extra(Id.RedEyesDarkDragoon);
        Check(test.Select(HintMsg.SpSummon, test.Extra(Id.DarkMagicianTheDragonKnight), dragoon) == dragoon,
            "Establish a Dragoon with cards in hand");
        test.Finish();
    }

    private static void FaceDownApprentice(Deck deck)
    {
        foreach (string state in new[] { "no offer", "Colossus", "clear" })
        {
            // Model the T2 position after Circle. This fixture sets our known
            // Apprentice face down directly. It does not resolve Abyss.
            var test = Hand(deck, Id.DarkMagician, 88570004, Id.ApprenticeLllusionMagician,
                Id.SolemnStrike, Id.DarkMagicalCircle, Id.MagicianNavigation, Id.WindwitchIceBell);
            test.duel.Turn = 2;
            test.ai.OnNewTurn();
            test.ai.OnNewPhase();
            var circle = test.Backrow(Id.DarkMagicalCircle, 2, true);
            test.Chain(circle);
            test.Finish(true);
            test.Backrow(Id.SolemnStrike, 1);
            test.ToGrave(test.bot.Hand.First(c => c.IsCode(Id.WindwitchIceBell)));
            var apprentice = test.FieldMonster(test.bot.Hand[2], 2);
            apprentice.Position = (int)CardPosition.FaceDownDefence;
            test.Backrow(Id.MagicianNavigation, 3);
            var enemy = test.duel.Fields[1];
            enemy.SpellZone[1] = Card(0, CardLocation.SpellZone, 1);
            enemy.SpellZone[1].Position = (int)CardPosition.FaceDownDefence;
            if (state == "Colossus")
                enemy.MonsterZone[0] = PublicMonster(15291624, 1, 2600);
            var destruction = test.Extra(Id.DarkMagicianOfDestruction);
            var main = test.Offered(null);
            main.CanBattlePhase = true;
            if (state != "no offer")
                main.SpecialSummonableCards.Add(destruction);
            var action = test.ai.OnSelectIdleCmd(main).Action;
            if (state != "clear")
            {
                Check(action != Action.SpSummon && !test.ai.HaveSelectedCards(),
                    "Keep the set Apprentice without a live Destruction search, " + state);
                continue;
            }
            Check(action == Action.SpSummon, "Use the offered Destruction with our face-down Apprentice");
            if (action != Action.SpSummon)
                continue;
            Check(test.ai.HaveSelectedCards() && test.Select(HintMsg.Remove, apprentice) == apprentice,
                "Banish our face-down Apprentice for Destruction");
            test.bot.MonsterZone[2] = null;
            apprentice.Location = CardLocation.Removed;
            apprentice.Position = (int)CardPosition.FaceUpAttack;
            test.bot.Banished.Add(apprentice);
            test.ai.OnMove(apprentice, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Removed);
            test.bot.ExtraDeck.Remove(destruction);
            test.FieldMonster(destruction, 2);
            typeof(ClientCard).GetProperty("Alias").SetValue(destruction, Id.DarkMagician, null);
            test.duel.SummoningCards.Add(destruction);
            test.ai.OnSpSummoned();
            test.duel.SummoningCards.Clear();
            Check(test.ai.OnSelectEffectYn(destruction, destruction.Id * 16), "Activate Destruction's search");
            test.Chain(destruction);
            test.duel.SolvingChainIndex = 1;
            var gaze = Card(Id.GazeOfTimaeus);
            var rod = Card(Id.MagiciansRod);
            var curtain = Card(41350418);
            Check(test.Select(HintMsg.AddToHand, curtain, gaze, rod) == rod,
                "Use the available normal summon to add Rod");
            rod.Location = CardLocation.Hand;
            test.bot.Hand.Add(rod);
            test.Finish();
            main = test.Offered(rod);
            main.CanBattlePhase = true;
            main.MonsterSetableCards.Add(rod);
            Check(test.ai.OnSelectIdleCmd(main).Action == Action.Summon, "Continue with the searched Rod");
            test.duel.LastSummonPlayer = 0;
            test.ai.OnSummoning();
            test.FieldMonster(rod, 0);
            Check(test.ai.OnSelectEffectYn(rod, rod.Id * 16), "Use Rod's search");
            test.Chain(rod);
            test.duel.SolvingChainIndex = 1;
            Check(test.Select(HintMsg.AddToHand, gaze, Card(Id.SoulServant), curtain) == curtain,
                "Use Rod to deploy another attacker with Curtain");
            curtain.Location = CardLocation.Hand;
            test.bot.Hand.Add(curtain);
            test.Finish();
            main = test.Offered(null, curtain);
            main.CanBattlePhase = true;
            main.SpellSetableCards.Add(curtain);
            main.SpecialSummonableCards.Add(test.Extra(Id.Masquerena));
            Check(test.ai.OnSelectIdleCmd(main).Action == Action.Activate, "Use Curtain before linking");
            test.bot.Hand.Remove(curtain);
            curtain.Location = CardLocation.SpellZone;
            test.Chain(curtain);
            test.duel.SolvingChainIndex = 1;
            var dm = Card(Id.DarkMagician);
            Check(test.ai.OnSelectYesNo(curtain.Id * 16 + 1)
                && test.Select(HintMsg.SpSummon, test.bot.Hand[0], dm) == dm,
                "Summon the deck copy for Curtain");
            test.FieldMonster(dm, 4);
            Check(test.ai.OnSelectYesNo(curtain.Id * 16 + 2)
                && test.Select(HintMsg.AddToHand, Card(Id.SoulServant), gaze) == gaze,
                "Complete the search for Gaze");
            test.Finish();
        }
    }

    private static int Main(string[] args)
    {
        if (args.Length != 2)
            return 2;
        try
        {
            Config.Load(new string[0]);
            NamedCardsManager.Init(args[0]);
            DecksManager.Init();
            var deck = Deck.Load(args[1]);
            Check(DecksManager.HasDeck("DarkMagician") && deck != null && deck.Cards.Count == 40
                && deck.ExtraCards.Count == 15 && deck.ExtraCards.Count(c => Card(c.Id).IsCode(Id.RedEyesDarkDragoon)) == 2,
                "supply the DarkMagician deck with both Dragoons");
            new DarkMagicianChecks(deck).Opening(false);
            new DarkMagicianChecks(deck).Opening(true);
            new DarkMagicianChecks(deck).Interruptions();
            new DarkMagicianChecks(deck).OpponentTurn();
            new DarkMagicianChecks(deck).Traps();
            new DarkMagicianChecks(deck).Windwitch();
            new DarkMagicianChecks(deck).Recovery();
            new DarkMagicianChecks(deck).DeferredLink();
            new DarkMagicianChecks(deck).NextDraw();
            new DarkMagicianChecks(deck).ServantOpening();
            PlannerDecisions(deck);
            VariantDispatch(deck);
            ControlChoices(deck);
            MonsterImmunity(deck);
            IceBellDamage(deck);
        WindwitchFromHand(deck);
        BattleGaze(deck);
            CurtainUnderDrawEffects(deck);
            ShortFusion(deck);
            NavigationDefense(deck);
            RankSevenPressure(deck);
            GraveyardLock(deck);
            KeepPermanentAttacker(deck);
            InterruptedDraw(deck);
            InterruptionWindows(deck);
            SoulSearch(deck);
            EmergencyDefense(deck);
            ExhaustedWindwitch(deck);
            PlayThroughMaxx(deck);
            PreserveResponses(deck);
            ApprenticeRecovery(deck);
            ApprenticeUnderMaxx(deck);
            ReserveSecondDiscard(deck);
            ExposedServant(deck);
            ChaosReturn(deck);
            EvadeChains(deck);
            AzaminaGraveLock(deck);
            ApprenticeBeforeGlass(deck);
            FaceDownApprentice(deck);
            BudgetAndDraw(deck);
            Console.WriteLine("PASS {0} DarkMagician synthetic assertions.", checks);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL after {0} assertions: {1}", checks, ex);
            return 1;
        }
    }
}
