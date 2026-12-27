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

// Synthetic legal offers for the two basic Tactics openings. This fixture supplies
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
