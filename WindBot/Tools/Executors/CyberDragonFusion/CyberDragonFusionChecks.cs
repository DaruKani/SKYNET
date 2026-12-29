using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.Network;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using Id = WindBot.Game.AI.Decks.CyberDragonFusionExecutor.CardId;
using Action = WindBot.Game.MainPhaseAction.MainAction;

// Synthetic legal offers. Run against the Standard CDB and AI_CyberDragonFusion.ydk.
internal static class CyberDragonFusionChecks
{
    private static Deck deck;
    private static Duel duel;
    private static GameAI ai;
    private static ClientField bot;
    private static int checks;

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("FAIL " + message);
        Console.WriteLine("PASS " + message);
        checks++;
    }

    private static ClientCard Make(int id, CardLocation location)
    {
        return new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = 0 };
    }

    // Populate the same dynamic fields used by the dispatcher after a card update.
    private static void UpdateStats(ClientCard card, int? attack = null, int? level = null)
    {
        NamedCard data = card.Data;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        using (var reader = new BinaryReader(stream))
        {
            writer.Write((int)(Query.Type | Query.Level | Query.Rank | Query.Race | Query.Attribute
                | Query.Attack | Query.Defence | Query.BaseAttack | Query.BaseDefence | Query.Link));
            writer.Write(data.Type);
            writer.Write(level ?? (data.HasType(CardType.Xyz) || data.HasType(CardType.Link) ? 0 : data.Level));
            writer.Write(data.HasType(CardType.Xyz) ? data.Level : 0);
            writer.Write(data.Attribute);
            writer.Write(data.Race);
            writer.Write(attack ?? data.Attack);
            writer.Write(data.Defense);
            writer.Write(data.Attack);
            writer.Write(data.Defense);
            writer.Write(data.HasType(CardType.Link) ? data.Level : 0);
            writer.Write(data.LinkMarker);
            stream.Position = 0;
            card.Update(reader, duel);
        }
    }

    private static ClientCard Body(int id, int slot)
    {
        ClientCard card = Make(id, CardLocation.MonsterZone);
        UpdateStats(card);
        card.Sequence = slot;
        bot.MonsterZone[slot] = card;
        return card;
    }

    private static void Start(int turn = 1, params int[] hand)
    {
        duel = new Duel { Turn = turn, Player = 0, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
        bot = duel.Fields[0];
        bot.Init(deck.Cards.Count - hand.Length, 0, 0);
        var remaining = deck.Cards.ToList();
        foreach (int id in hand)
        {
            NamedCard printing = remaining.First(c => c.Id == id || NamedCard.IsAltartAlias(c.Id, c.Alias) && c.Alias == id);
            remaining.Remove(printing);
            ClientCard card = Make(printing.Id, CardLocation.Hand);
            UpdateStats(card);
            card.Sequence = bot.Hand.Count;
            bot.Hand.Add(card);
        }
        bot.SetInitialDeck(remaining);
        duel.Fields[1].Init(40, 0, 1);
        duel.Fields[1].LifePoints = bot.LifePoints = 8000;
        foreach (NamedCard card in deck.ExtraCards)
        {
            ClientCard extra = Make(card.Id, CardLocation.Extra);
            UpdateStats(extra);
            extra.Sequence = bot.ExtraDeck.Count;
            bot.ExtraDeck.Add(extra);
        }
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "CyberDragonFusion", Dialog = "default" }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        ai.OnNewTurn();
        ai.OnNewPhase();
    }

    private static Action Offer(bool bond, bool little = false)
    {
        duel.MainPhase = new MainPhase { CanEndPhase = true };
        if (bond)
        {
            duel.MainPhase.ActivableCards.Add(Make(Id.Bond, CardLocation.Hand));
            duel.MainPhase.ActivableDescs.Add(0);
            duel.MainPhase.ActivableIndexes.Add(0);
        }
        if (little)
            duel.MainPhase.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == Id.Little));
        return ai.OnSelectIdleCmd(duel.MainPhase).Action;
    }

    private static void ResolveFusion(int spell, int fusion, bool negated = false)
    {
        BeginLink(Make(spell, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        if (negated)
            duel.NegatedChainIndexList.Add(1);
        else
        {
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == fusion));
            ai.OnMove(Body(fusion, 0), 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        }
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void BondChecks()
    {
        Start();
        Check(NamedCard.Get(Id.Eternity).Attack == 2800 && NamedCard.Get(Id.Rampage).Attack == 2100
            && NamedCard.Get(Id.Dawn).Attack == 0, "Printed Fusion attacks match the Standard deck");
        Check(Offer(true) == Action.Activate, "First Power Bond can resolve safely");
        ResolveFusion(Id.Bond, Id.Rampage);
        Check(Offer(true) == Action.ToEndPhase, "Do not stack two Rampage damage payments at 8000 LP");
        bot.MonsterZone[0] = null;
        Check(Offer(true) == Action.ToEndPhase, "Using Rampage as material does not clear End Phase damage");
        duel.Turn = 3;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Check(Offer(true) == Action.Activate, "Damage does not carry over to another turn");
        Start();
        ResolveFusion(Id.Bond, Id.Rampage, true);
        Check(Offer(true) == Action.Activate, "A negated Bond leaves no pending damage");
        ResolveFusion(Id.Cyberload, Id.Rampage);
        Check(Offer(true) == Action.Activate, "Cyberload summoning Rampage does not incur Bond damage");
        Start();
        ResolveFusion(Id.Bond, Id.Dawn);
        Check(Offer(true) == Action.Activate, "Zero original ATK does not incur Bond damage");
        Start();
        bot.LifePoints = 2800;
        Check(Offer(true) == Action.ToEndPhase, "Avoid lethal damage when Eternity may be required");
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Eternity));
        Check(Offer(true) == Action.Activate, "Rampage is affordable with Eternity out of the Extra Deck");
        bot.LifePoints = 2100;
        Check(Offer(true) == Action.ToEndPhase, "Do not spend the last 2100 LP on Rampage");
    }

    private static void LittleKnightChecks()
    {
        Start();
        ClientCard wurm = Body(Id.Wurm, 0);
        ClientCard nachster = Body(Id.Nachster, 1);
        Check(Offer(false) == Action.ToEndPhase, "Never synthesize Little Knight through a Machine lock");
        Check(Offer(true, true) == Action.Activate, "Preserve the Fusion route before the fallback");
        Check(Offer(false, true) == Action.SpSummon, "Use stranded Wurm and Nachster on turn one");
        var selected = ai.OnSelectCard(new[] { nachster, wurm }, 2, 2, HintMsg.LinkMaterial, false);
        Check(selected.Count == 2 && selected.Contains(wurm) && selected.Contains(nachster),
            "Use the two offered effect monsters");
        ai.CleanSelectMaterials();
        duel.Turn = 3;
        Check(Offer(false, true) == Action.ToEndPhase, "Keep bodies before combat");
        duel.Phase = DuelPhase.Main2;
        Check(Offer(false, true) == Action.SpSummon, "Convert spent bodies in Main Phase 2");
        ai.CleanSelectMaterials();
        Body(Id.Rampage, 2);
        Check(Offer(false, true) == Action.ToEndPhase, "Preserve Wurm for Nova when Rampage is on the field");
    }

    private static void BeginLink(ClientCard card, int desc = 0)
    {
        duel.LastChainLocation = card.Location;
        ai.OnChaining(card, card.Controller);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, desc));
        duel.LastChainPlayer = card.Controller;
    }

    private static void FinishChain()
    {
        ai.OnChainEnd();
        duel.LastChainPlayer = -1;
        duel.LastChainLocation = 0;
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.SolvingChainIndex = 0;
        duel.NegatedChainIndexList.Clear();
    }

    private static void NegateWithAsh(ClientCard starter, int desc)
    {
        BeginLink(starter, desc);
        ClientCard ash = Make(Id.AshBlossomJoyousSpring, CardLocation.Grave);
        ash.Controller = 1;
        duel.Fields[1].Graveyard.Add(ash);
        BeginLink(ash);
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static MainPhaseAction StarterOffer(int spell)
    {
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = duel.Turn > 1 };
        ClientCard core = bot.Hand.First(c => c.Id == Id.Core);
        menu.SummonableCards.Add(core);
        menu.ActivableCards.Add(bot.Hand.First(c => c.Id == spell));
        menu.ActivableDescs.Add(spell == Id.Future ? Id.Future * 16 : 0);
        menu.ActivableIndexes.Add(0);
        return ai.OnSelectIdleCmd(menu);
    }

    private static void FutureOrigin(bool set, bool crowded)
    {
        if (crowded)
            Start(3, Id.Future, Id.Dragon, Id.InfiniteImpermanence, Id.InfiniteImpermanence,
                Id.CalledByTheGrave, Id.HarpiesFeatherDuster);
        else
            Start(3, Id.Future, Id.Dragon);
        ClientCard future = bot.Hand.First(c => c.Id == Id.Future);
        int slot = 0;
        foreach (ClientCard card in bot.Hand.Where(c => c.Id != Id.Dragon && (set || c != future)).ToArray())
        {
            bot.Hand.Remove(card);
            card.Location = CardLocation.SpellZone;
            card.Position = (int)CardPosition.FaceDownDefence;
            card.Sequence = slot;
            bot.SpellZone[slot++] = card;
        }
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.ActivableIndexes.Add(0);
        menu.ActivableCards.Add(future);
        menu.ActivableDescs.Add(Id.Future * 16);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        string origin = set ? "set Future" : "Future in hand";
        Check(action.Action == Action.Activate && action.Index == 0 && !ai.HaveSelectedCards(),
            "Use " + origin + " with Cyber Dragon on turn three and " + slot + " occupied spell zones");
        object step = ai.Executor.GetType().GetField("expected", BindingFlags.NonPublic | BindingFlags.Instance)
            .GetValue(ai.Executor);
        object after = step == null ? null : step.GetType().GetField("After").GetValue(step);
        Check(after != null && (int)after.GetType().GetField("SpellSpace").GetValue(after) == (crowded ? 0 : 4),
            "Count the occupied slot exactly once when activating " + origin);
    }

    private static void StarterChecks()
    {
        Start(1, Id.Future, Id.Core, Id.Emergency, Id.InfiniteImpermanence, Id.EffectVeiler);
        ClientCard future = bot.Hand.First(c => c.Id == Id.Future);
        Check(future.RawId != future.Id && bot.GetCardCountInDeck(Id.Core) == 2,
            "The Overframe starter and remaining copies use effective identities");
        Check(StarterOffer(Id.Future).Action == Action.Activate && !ai.HaveSelectedCards(),
            "Choose Future over a normal Core on turn one without speculative selections");
        bot.Hand.Remove(future);
        bot.SpellZone[0] = future;
        future.Location = CardLocation.SpellZone;
        ai.OnMove(future, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
        NegateWithAsh(future, Id.Future * 16);
        Check(StarterOffer(Id.Emergency).Action == Action.Summon && !ai.HaveSelectedCards(),
            "After Ash negates Future, summon Core instead of spending Emergency on a duplicate");

        Start(2, Id.Future, Id.Core, Id.InfiniteImpermanence, Id.EffectVeiler, Id.CalledByTheGrave, Id.Herz);
        ClientCard blocker = Make(69247929, CardLocation.MonsterZone); // Gene-Warped Warwolf
        blocker.Controller = 1;
        UpdateStats(blocker);
        duel.Fields[1].MonsterZone[0] = blocker;
        Check(StarterOffer(Id.Future).Action == Action.Summon && !ai.HaveSelectedCards(),
            "Against one 2000 ATK monster, choose Core over Future's attack lock");

        Start(2, Id.Future, Id.Core, Id.AshBlossomJoyousSpring);
        duel.Fields[1].LifePoints = 2000;
        Body(Id.Dragon, 0).CanDirectAttack = true;
        Action decision = StarterOffer(Id.Future).Action;
        Check(decision == Action.ToBattlePhase || decision == Action.Summon,
            "Do not replace a lethal direct attack with an attack restriction");
    }

    private static void LinkChoice(bool duplicate)
    {
        Start(1, Id.Bond, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence,
            duplicate ? Id.AshBlossomJoyousSpring : Id.EffectVeiler, Id.CalledByTheGrave);
        ClientCard knight = Body(Id.Knight, 5);
        ClientCard chimera = Body(Id.Chimera, 0);
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Knight));
        bot.Graveyard.Add(Make(Id.Night, CardLocation.Grave));
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        foreach (int id in new[] { Id.Genius, Id.Little })
        {
            ClientCard card = bot.ExtraDeck.First(c => c.Id == id);
            card.ActionIndex[(int)Action.SpSummon] = menu.SpecialSummonableCards.Count;
            menu.SpecialSummonableCards.Add(card);
        }
        MainPhaseAction decision = ai.OnSelectIdleCmd(menu);
        Check(decision.Action == Action.SpSummon && decision.Index == (duplicate ? 0 : 1),
            duplicate ? "Spend redundant interaction to enable the rail line" : "Keep unique interaction on the compact line");
        var selected = ai.OnSelectCard(new[] { chimera, knight }, 2, 2, HintMsg.LinkMaterial, false);
        Check(selected.Count == 2 && selected.Contains(knight) && selected.Contains(chimera),
            "Only the accepted Link line owns the offered pair");
    }

    private static void CostRecovery()
    {
        Start(1, Id.Night, Id.Emergency, Id.InfiniteImpermanence);
        ClientCard chimera = Body(Id.Chimera, 0);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.ActivableCards.Add(chimera);
        menu.ActivableDescs.Add(Id.Chimera * 16);
        menu.ActivableIndexes.Add(0);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Try Chimera with a live Bond search");
        ClientCard night = bot.Hand.First(c => c.Id == Id.Night);
        ClientCard emergency = bot.Hand.First(c => c.Id == Id.Emergency);
        var cost = ai.OnSelectCard(new[] { emergency, night }, 1, 1, HintMsg.Discard, false);
        Check(cost.Count == 1 && cost[0] == night, "Discard Clockwork Night before the chain is built");
        bot.Hand.Remove(night);
        night.Location = CardLocation.Grave;
        bot.Graveyard.Add(night);
        ai.OnMove(night, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
        NegateWithAsh(chimera, Id.Chimera * 16);
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.ActivableCards.Add(emergency);
        menu.ActivableDescs.Add(0);
        menu.ActivableIndexes.Add(0);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate && bot.Graveyard.Contains(night)
            && !bot.HasInHand(Id.Bond), "Replan with Emergency after paying Chimera's negated search cost");
        BeginLink(Make(Id.Emergency, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        ClientCard core = Make(Id.Core, CardLocation.Deck);
        var target = ai.OnSelectCard(new[] { Make(Id.Dragon, CardLocation.Deck), core }, 1, 1, HintMsg.AddToHand, false);
        Check(target.Count == 1 && target[0] == core && !ai.HaveSelectedCards(),
            "The next search has no leftover Chimera discard selection");
    }

    private static void AdditionalNormal()
    {
        Start(1, Id.Core, Id.EffectVeiler);
        // Realm's summon can be reported outside chain resolution. The next
        // main menu is authoritative even when a prior summon was observed.
        duel.LastSummonPlayer = 0;
        duel.SummoningCards.Add(Body(Id.Chimera, 0));
        ai.OnSummoning();
        duel.SummoningCards.Clear();
        bot.MonsterZone[0] = null;
        Body(Id.Rampage, 0);
        Body(Id.Little, 5);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.SummonableCards.Add(bot.Hand[1]);
        bot.Hand[0].ActionIndex[(int)Action.Summon] = 1;
        menu.SummonableCards.Add(bot.Hand[0]);
        MainPhaseAction decision = ai.OnSelectIdleCmd(menu);
        Check(decision.Action == Action.Summon && decision.Index == 1,
            "The server still offers Core after an additional normal summon from Realm");
    }

    private static void MaterialPrompts()
    {
        Start();
        ClientCard future = Make(Id.Future, CardLocation.SpellZone);
        BeginLink(future);
        ClientCard other = Make(23434538, CardLocation.Grave); // Maxx "C"
        other.Controller = 1;
        BeginLink(other);
        duel.SolvingChainIndex = 2;
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        ClientCard eternity = bot.ExtraDeck.Single(c => c.Id == Id.Eternity);
        ClientCard dawn = bot.ExtraDeck.Single(c => c.Id == Id.Dawn);
        var fusion = ai.OnSelectCard(new[] { dawn, eternity }, 1, 1, HintMsg.SpSummon, false);
        Check(fusion.Count == 1 && fusion[0] == eternity, "Resolve Future from its own link beneath an opposing response");
        ClientCard core = Make(Id.Core, CardLocation.Deck);
        ClientCard duplicate = Make(Id.Core, CardLocation.Deck);
        ClientCard herz = Make(Id.Herz, CardLocation.Deck);
        ClientCard dragon = Make(Id.Dragon, CardLocation.Deck);
        var first = ai.OnSelectCard(new[] { dragon, core, herz }, 1, 1, HintMsg.FusionMaterial, false);
        var second = ai.OnSelectCard(new[] { duplicate, dragon, herz }, 1, 1, HintMsg.FusionMaterial, false);
        var third = ai.OnSelectCard(new[] { dragon }, 1, 1, HintMsg.FusionMaterial, false);
        Check(first.Single() == core && second.Single() == herz && third.Single() == dragon,
            "Repeated Future prompts select distinct offered materials including Cyber Dragon");
        ai.OnChainSolved(1);
        FinishChain();
        Check(!ai.HaveSelectedCards(), "No material preference remains after resolution");
    }

    private static void ConvexChecks()
    {
        Start(2, Id.Disablaster, Id.Convex, Id.EffectVeiler, Id.InfiniteImpermanence);
        Body(Id.Nachster, 2);
        ClientCard fortress = bot.Hand.First(c => c.Id == Id.Disablaster);
        ClientCard convex = bot.Hand.First(c => c.Id == Id.Convex);
        ClientCard other = Make(Id.Core, CardLocation.MonsterZone);
        other.Controller = 1;
        UpdateStats(other);
        duel.Fields[1].MonsterZone[0] = other;
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.SpecialSummonableCards.Add(fortress);
        menu.ActivableCards.Add(convex);
        menu.ActivableDescs.Add(Id.Convex * 16);
        menu.ActivableIndexes.Add(0);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.SpSummon,
            "Offer Disablaster before activating Convex after the normal summon");
        bot.Hand.Remove(fortress);
        fortress.Location = CardLocation.MonsterZone;
        fortress.Sequence = 0;
        bot.MonsterZone[0] = fortress;
        ai.OnMove(fortress, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.ActivableCards.Add(convex);
        menu.ActivableDescs.Add(Id.Convex * 16);
        menu.ActivableIndexes.Add(0);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate,
            "Activate the hand effect of Convex with a level five Machine available");
        BeginLink(convex, Id.Convex * 16);
        duel.SolvingChainIndex = 1;
        bot.Hand.Remove(convex);
        convex.Location = CardLocation.MonsterZone;
        convex.Position = (int)CardPosition.FaceUpDefence;
        convex.Sequence = 1;
        bot.MonsterZone[1] = convex;
        ai.OnMove(convex, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
        Check(ai.OnSelectYesNo(Id.Convex * 16 + 2), "Accept the optional level copy after Convex resolves its summon");
        var target = ai.OnSelectCard(new[] { other, fortress }, 1, 1, HintMsg.Faceup, false);
        Check(target.Single() == fortress, "Copy the offered level five Machine over an opposing level two Machine");
        UpdateStats(convex, level: fortress.Level);
        ai.OnChainSolved(1);
        FinishChain();
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == Id.Nova));
        Check(convex.Data.Level == 4 && convex.Level == 5 && ai.OnSelectIdleCmd(menu).Action == Action.SpSummon,
            "Use the updated level of Convex for Cyber Dragon Nova");
        var pair = ai.OnSelectCard(new[] { convex, fortress }, 2, 2, HintMsg.XyzMaterial, false);
        Check(pair.Count == 2 && pair.Contains(convex) && pair.Contains(fortress),
            "Use both offered level five Machines as Xyz material");

        Start();
        ClientCard changed = Body(Id.Disablaster, 0);
        UpdateStats(changed, level: 3);
        ClientCard current = Body(Id.Convex, 1);
        BeginLink(current, Id.Convex * 16);
        duel.SolvingChainIndex = 1;
        Check(!ai.OnSelectYesNo(Id.Convex * 16 + 2),
            "Decline the level copy when Disablaster is no longer level five");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void InterruptedSearch()
    {
        Start(1, Id.Core, Id.Nachster);
        ClientCard droll = Make(94145021, CardLocation.Grave); // Droll & Lock Bird
        droll.Controller = 1;
        BeginLink(droll);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        bot.Hand.Clear();
        ClientCard core = Body(Id.Core, 0);
        ClientCard nachster = Body(Id.Nachster, 1);
        Check(Offer(false, true) == Action.SpSummon, "Use Core and Nachster for interaction when Droll blocks searches");
        var selected = ai.OnSelectCard(new[] { nachster, core }, 2, 2, HintMsg.LinkMaterial, false);
        Check(selected.Count == 2 && selected.Contains(core) && selected.Contains(nachster),
            "Use the actual offered pair after Droll");
        duel.Turn = 3;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Check(Offer(false, true) == Action.ToEndPhase, "Retire the search lock on the following turn");
    }

    private static void ContactMaterials()
    {
        Start(2, Id.AshBlossomJoyousSpring);
        duel.Player = 1;
        ClientCard infinity = Body(Id.Infinity, 0);
        infinity.RawOverlays.Add(Id.Nova);
        ClientCard core = Make(Id.Core, CardLocation.MonsterZone);
        core.Controller = 1;
        UpdateStats(core);
        duel.Fields[1].MonsterZone[0] = core;
        BeginLink(core, Id.Core * 16);
        var offers = new[] { bot.Hand[0], infinity };
        var effects = new[] { 0, 0 };
        var optional = new[] { false, false };
        Body(Id.Dragon, 1);
        Check(ai.OnSelectChain(offers, effects, optional) == 0,
            "Our own Cyber Dragon and Infinity can still make Fortress without Core");
        Body(Id.Nachster, 1);
        Check(ai.OnSelectChain(offers, effects, optional) == 0,
            "A live Nachster can still supply the Dragon name");
        Body(Id.Disablaster, 1);
        Check(ai.OnSelectChain(offers, effects, optional) == 0,
            "An on-field Pendulum cannot pay Fortress's graveyard cost");
        Body(Id.Regulus, 1);
        Check(ai.OnSelectChain(offers, effects, optional) == 1,
            "Two ordinary Machine materials justify using Infinity on Core");
        Body(Id.Nachster, 2);
        Check(ai.OnSelectChain(offers, effects, optional) == 1,
            "Two ordinary Machines remain exposed after another contact consumes Nachster");
        bot.MonsterZone[2] = null;
        ClientCard macro = Make(30241314, CardLocation.SpellZone); // Macro Cosmos
        macro.Controller = 1;
        duel.Fields[1].SpellZone[0] = macro;
        Check(ai.OnSelectChain(offers, effects, optional) == 0,
            "Preserve normal priority when Macro Cosmos redirects graveyard costs");
        Disable(macro);
        Check(ai.OnSelectChain(offers, effects, optional) == 1, "A disabled Macro Cosmos cannot stop Fortress");
        FinishChain();
    }

    private static void DawnCost()
    {
        Start(2, Id.Dragon, Id.Nachster, Id.Core);
        duel.Player = 1;
        ClientCard dragon = LeaveHand(Id.Dragon, CardLocation.Grave);
        ClientCard nachster = LeaveHand(Id.Nachster, CardLocation.Grave);
        ClientCard core = LeaveHand(Id.Core, CardLocation.Grave);
        ClientCard infinity = Body(Id.Infinity, 0);
        infinity.RawOverlays.Add(Id.Nova);
        ClientCard dawn = Body(Id.Dawn, 3);
        ClientCard spell = Make(Id.Rev, CardLocation.SpellZone);
        spell.Controller = 1;
        duel.Fields[1].SpellZone[0] = spell;
        BeginLink(spell);
        int negate = Id.Dawn * 16 + 1;
        Check(ai.OnSelectChain(new[] { dawn }, new[] { negate }, new[] { false }) == 0,
            "Offer Dawn against the opposing Revsystem");
        BeginLink(dawn, negate);
        var group = new[] { infinity, dawn, dragon, nachster };
        var first = ai.OnSelectCard(group, 1, 1, HintMsg.Remove, false);
        Check(first.Count == 1 && (first[0] == dragon || first[0] == nachster),
            "Start Dawn's two-card graveyard cost instead of banishing Infinity or Dawn");
        ClientCard remaining = first[0] == dragon ? nachster : dragon;
        var second = ai.OnSelectCard(new[] { remaining }, 1, 1, HintMsg.Remove, false);
        Check(second.Count == 1 && second[0] == remaining, "Complete Dawn's payment from the fresh forward offer");
        FinishChain();

        BeginLink(spell);
        BeginLink(dawn, negate);
        first = ai.OnSelectCard(new[] { dawn, core, dragon, nachster }, 1, 1, HintMsg.Remove, false);
        Check(first.Count == 1 && (first[0] == dragon || first[0] == nachster), "Keep Core available for a later recovery");
        remaining = first[0] == dragon ? nachster : dragon;
        second = ai.OnSelectCard(new[] { core, remaining }, 1, 1, HintMsg.Remove, false);
        Check(second.Count == 1 && second[0] == remaining, "Preserve Core when the second payment order changes");
        FinishChain();

        BeginLink(spell);
        BeginLink(dawn, negate);
        first = ai.OnSelectCard(new[] { dragon, dawn }, 1, 1, HintMsg.Remove, false);
        Check(first.Count == 1 && first[0] == dawn, "A single graveyard monster cannot pay Dawn's two-card cost");
        FinishChain();
        BeginLink(spell);
        BeginLink(dawn, Id.Dawn * 16);
        Check(ai.OnSelectCard(group, 1, 1, HintMsg.Remove, false).Single() == infinity,
            "Dawn's recovery effect does not select a banish cost");
        FinishChain();
        BeginLink(spell);
        BeginLink(dawn, negate);
        duel.SolvingChainIndex = 2;
        Check(ai.OnSelectCard(group, 1, 1, HintMsg.Remove, false).Single() == infinity,
            "Do not apply the cost policy during resolution");
        FinishChain();

        BeginLink(spell);
        BeginLink(dawn, negate);
        Check(ai.OnSelectCard(group, 1, 1, HintMsg.Remove, false).Single().Location == CardLocation.Grave,
            "Begin a graveyard payment before the chain is retired");
        FinishChain();
        BeginLink(spell);
        BeginLink(dawn, negate);
        Check(ai.OnSelectCard(group, 1, 1, 0, false).Single() == infinity,
            "A new link cannot inherit an unfinished payment without a banish hint");
        FinishChain();
        ClientCard enemyDawn = Make(Id.Dawn, CardLocation.MonsterZone);
        enemyDawn.Controller = 1;
        BeginLink(enemyDawn, negate);
        Check(ai.OnSelectCard(group, 1, 1, HintMsg.Remove, false).Single() == infinity,
            "Never apply our payment preference to the opponent's link");
        FinishChain();

        Start(2, Id.Dragon, Id.Dragon);
        duel.Player = 1;
        ClientCard a = LeaveHand(Id.Dragon, CardLocation.Grave);
        ClientCard b = LeaveHand(Id.Dragon, CardLocation.Grave);
        dawn = Body(Id.Dawn, 1);
        BeginLink(spell);
        BeginLink(dawn, negate);
        first = ai.OnSelectCard(new[] { dawn, a, b }, 1, 1, HintMsg.Remove, false);
        Check(first.Count == 1 && (first[0] == a || first[0] == b), "A pair of identical printings can pay Dawn's cost");
        remaining = first[0] == a ? b : a;
        second = ai.OnSelectCard(new[] { remaining }, 1, 1, HintMsg.Remove, false);
        Check(second.Count == 1 && second[0] == remaining && first[0] != second[0],
            "Pay with two distinct physical copies");
        FinishChain();
    }

    private static void ContactChecks()
    {
        Start(2, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence);
        duel.Player = 1;
        ClientCard ash = bot.Hand[0];
        ClientCard impermanence = LeaveHand(Id.InfiniteImpermanence, CardLocation.SpellZone);
        ClientCard infinity = Body(Id.Infinity, 1);
        infinity.RawOverlays.Add(Id.Nova);
        ClientCard rocket = Body(Id.Rocket, 2);
        rocket.RawOverlays.Add(Id.Gustav);
        ClientCard core = Make(Id.Core, CardLocation.MonsterZone);
        UpdateStats(core);
        core.Controller = 1;
        duel.Fields[1].MonsterZone[0] = core;
        BeginLink(core, Id.Core * 16);
        int negate = Id.Rocket * 16 + 1;
        var both = new[] { ash, infinity, rocket };
        var effects = new[] { 0, 0, negate };
        var optional = new[] { false, false, false };
        Check(ai.OnSelectChain(both, effects, optional) == 2,
            "Destroy the lone Core with Rocket and keep Infinity's material");
        Check(ai.OnSelectChain(new[] { ash, impermanence, infinity }, new[] { 0, 0, 0 }, optional) == 2,
            "Destroy Core with Infinity ahead of Ash and Impermanence when Rocket is unavailable");
        Check(ai.OnSelectChain(new[] { ash }, new[] { 0 }, new[] { false }) == 0,
            "Use the offered search negate when neither destruction is offered");
        duel.Player = 0;
        Check(ai.OnSelectChain(both, effects, optional) == 0, "Keep Ash priority during our turn");
        duel.Player = 1;
        duel.Phase = DuelPhase.Main2;
        Check(ai.OnSelectChain(both, effects, optional) == 2, "Prevent a contact Fusion in Main Phase 2");
        duel.Phase = DuelPhase.Main1;
        ClientCard second = Make(Id.Dragon, CardLocation.MonsterZone);
        second.Controller = 1;
        second.Sequence = 1;
        duel.Fields[1].MonsterZone[1] = second;
        Check(ai.OnSelectChain(both, effects, optional) == 0, "Another live Cyber Dragon can still enable Fortress");
        duel.Fields[1].MonsterZone[1] = null;
        bot.MonsterZone[2] = null;
        Check(ai.OnSelectChain(new[] { ash, infinity }, new[] { 0, 0 }, new[] { false, false }) == 0,
            "Keep the normal response priority with only one exposed Machine");
        bot.MonsterZone[2] = rocket;
        Disable(rocket);
        Check(ai.OnSelectChain(both, effects, optional) == 1, "Use Infinity if Rocket is disabled");
        infinity.RawOverlays.Clear();
        Check(ai.OnSelectChain(both, effects, optional) == 0, "No live destruction if Infinity cannot pay");
        infinity.RawOverlays.Add(Id.Nova);
        Disable(core);
        Check(ai.OnSelectChain(both, effects, optional) == 0, "Do not prioritize destruction for a disabled Core");
        FinishChain();
        ClientCard graveCore = Make(Id.Core, CardLocation.Grave);
        graveCore.Controller = 1;
        BeginLink(graveCore, Id.Core * 16 + 1);
        Check(ai.OnSelectChain(both, effects, optional) == 0, "Do not confuse Core's grave effect with a field search");
        FinishChain();
    }

    private static void OpposingTurn()
    {
        Start(2);
        duel.Player = 1;
        ClientCard infinity = Body(Id.Infinity, 0);
        infinity.RawOverlays.Add(Id.Nova);
        ClientCard removal = Make(12580477, CardLocation.SpellZone); // Raigeki
        removal.Controller = 1;
        duel.Fields[1].SpellZone[0] = removal;
        BeginLink(removal);
        Check(ai.OnSelectChain(new[] { infinity }, new[] { -1 }, new[] { false }) == 0,
            "Use Infinity against opposing removal when the chain offers its negate");
        FinishChain();
        BeginLink(Make(Id.InfiniteImpermanence, CardLocation.SpellZone));
        Check(ai.OnSelectChain(new[] { infinity }, new[] { -1 }, new[] { false }) == -1,
            "Preserve Infinity's material on a friendly chain");
    }

    private static void PreserveCombatAfterLink()
    {
        // Both normal-summon bodies have left. The paid Chimera line is still
        // live through Wurm and the graveyard, even with Future still in hand.
        Start(2, Id.InfiniteImpermanence, Id.Bond, Id.AshBlossomJoyousSpring, Id.Future,
            Id.AshBlossomJoyousSpring, Id.Herz);
        ClientCard chimera = Body(Id.Chimera, 0);
        BeginLink(chimera, Id.Chimera * 16);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        bot.MonsterZone[0] = null;
        Body(Id.Little, 6);
        foreach (int id in new[] { Id.Core, Id.Realm, Id.Night, Id.Chimera, Id.Knight, Id.Wurm })
            duel.AddCard(CardLocation.Grave, id, 0, -1, (int)CardPosition.FaceUpAttack);
        ClientCard warwolf = Make(69247929, CardLocation.MonsterZone); // Gene-Warped Warwolf
        warwolf.Controller = 1;
        UpdateStats(warwolf);
        duel.Fields[1].MonsterZone[0] = warwolf;
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        foreach (ClientCard card in new[] { bot.Hand[3], bot.Graveyard[2], bot.Hand[1], bot.Graveyard[5] })
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableDescs.Add(card.Id == Id.Future ? Id.Future * 16 : card.Id == Id.Wurm ? Id.Wurm * 16 + 1 : 0);
            menu.ActivableCards.Add(card);
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.Activate && menu.ActivableCards[move.Index].Id == Id.Wurm,
            "Extend with Wurm and keep battle damage after the compact Link summon");
    }

    private static void BattleChecks()
    {
        Start(2);
        duel.Phase = DuelPhase.BattleStep;
        duel.Fields[1].LifePoints = 1800;
        ai.OnNewPhase();
        ClientCard small = Body(Id.Core, 0);
        ClientCard finisher = Body(Id.Dragon, 1);
        small.CanDirectAttack = finisher.CanDirectAttack = true;
        finisher.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 1;
        duel.BattlePhase.CanMainPhaseTwo = true;
        duel.BattlePhase.AttackableCards.Add(small);
        duel.BattlePhase.AttackableCards.Add(finisher);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 1,
            "Lead with a lethal direct attacker at its offered battle index");

        ClientCard blocker = Make(Id.Dragon, CardLocation.MonsterZone);
        ClientCard lethal = Make(Id.Herz, CardLocation.MonsterZone);
        blocker.Controller = lethal.Controller = 1;
        lethal.Sequence = 1;
        UpdateStats(blocker);
        UpdateStats(lethal);
        duel.Fields[1].MonsterZone[0] = blocker;
        duel.Fields[1].MonsterZone[1] = lethal;
        finisher.CanDirectAttack = false;
        var replay = ai.OnSelectCard(new[] { blocker, lethal }, 1, 1, HintMsg.AttackTarget, true);
        Check(replay.Count == 1 && replay[0] == lethal, "Recompute lethal from the offered replay defenders");
    }

    private static void RemovalChecks()
    {
        Start(2, Id.Jizukiru);
        ClientCard small = Make(Id.Core, CardLocation.MonsterZone);
        ClientCard boss = Make(Id.Dragon, CardLocation.MonsterZone);
        small.Controller = boss.Controller = 1;
        boss.Sequence = 1;
        UpdateStats(small);
        UpdateStats(boss, 4000);
        duel.Fields[1].MonsterZone[0] = small;
        duel.Fields[1].MonsterZone[1] = boss;
        var menu = duel.MainPhase = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
        menu.SpecialSummonableCards.Add(bot.Hand.Single());
        Check(ai.OnSelectIdleCmd(menu).Action == Action.SpSummon, "Use Jizukiru to answer a boosted attacker");
        var tribute = ai.OnSelectCard(new[] { small, boss }, 1, 1, HintMsg.Remove, false);
        Check(tribute.Count == 1 && tribute[0] == boss, "Release the boosted 4000 ATK body from the offered pair");
        Check(ai.OnSelectPlace(Id.Wurm, 1, 0x02u) == 0x02u, "Use the only preferred offered zone");
    }

    private static ClientCard LeaveHand(int id, CardLocation destination, int slot = 0)
    {
        ClientCard card = bot.Hand.First(c => c.Id == id);
        bot.Hand.Remove(card);
        duel.AddCard(destination, card, 0, slot, (int)CardPosition.FaceUpAttack, card.RawId);
        ai.OnMove(card, 0, (int)CardLocation.Hand, 0, (int)destination);
        return card;
    }

    private static void OfferExtra(MainPhase menu, params int[] ids)
    {
        foreach (int id in ids)
        {
            ClientCard extra = bot.ExtraDeck.First(c => c.Id == id);
            extra.ActionIndex[(int)Action.SpSummon] = menu.SpecialSummonableCards.Count;
            menu.SpecialSummonableCards.Add(extra);
        }
    }

    private static void OfferHandEffect(MainPhase menu, int id, int desc = 0)
    {
        menu.ActivableIndexes.Add(menu.ActivableCards.Count);
        menu.ActivableCards.Add(bot.Hand.First(c => c.Id == id));
        menu.ActivableDescs.Add(desc);
    }

    private static void RegulusAfterKnight(ClientCard material)
    {
        // GameBehavior retires the multi-prompt material selector on SpSummoning.
        ai.CleanSelectMaterials();
        bot.MonsterZone[material.Sequence] = null;
        duel.AddCard(CardLocation.Grave, material, 0, 0, (int)CardPosition.FaceUpAttack, material.RawId);
        ai.OnMove(material, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Knight));
        ai.OnMove(Body(Id.Knight, 5), 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        OfferHandEffect(menu, Id.Regulus, Id.Regulus * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Follow the Link summon with the Regulus equip");
        var target = ai.OnSelectCard(new[] { material }, 1, 1, HintMsg.Target, false);
        Check(target.Single() == material && !ai.HaveSelectedCards(), "Equip the spent Machine from the offered graveyard");
    }

    private static void KnightAfterRevival()
    {
        Start(1, Id.Chimera, Id.Regulus, Id.AshBlossomJoyousSpring, Id.Nachster, Id.Dragon);
        LeaveHand(Id.Chimera, CardLocation.MonsterZone, 1);
        ClientCard nachster = LeaveHand(Id.Nachster, CardLocation.MonsterZone);
        ClientCard dragon = LeaveHand(Id.Dragon, CardLocation.Grave);
        BeginLink(nachster, Id.Nachster * 16 + 1);
        duel.SolvingChainIndex = 1;
        bot.Graveyard.Remove(dragon);
        duel.AddCard(CardLocation.MonsterZone, dragon, 0, 2, (int)CardPosition.FaceUpAttack, dragon.RawId);
        ai.OnMove(dragon, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
        ai.OnChainSolved(1);
        FinishChain();
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        OfferExtra(menu, Id.Camellia, Id.Genius, Id.Knuckle, Id.Knight);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.SpSummon && action.Index == 3,
            "Convert Nachster into Clockwork Knight after the Machine-only revival empties the graveyard");
        Check(ai.OnSelectCard(new[] { nachster }, 1, 1, HintMsg.LinkMaterial, false).Single() == nachster,
            "Use the offered low-ATK Nachster as Clockwork Knight material");
        RegulusAfterKnight(nachster);
    }

    private static void Disable(ClientCard core)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        using (var reader = new BinaryReader(stream))
        {
            writer.Write((int)Query.Status);
            writer.Write(1);
            stream.Position = 0;
            core.Update(reader, duel);
        }
    }

    private static void RepairColumn(bool closed)
    {
        Start(2, Id.Convex, Id.Repair, Id.Emergency, Id.Core, Id.Future, Id.Luminous, Id.Dragon, Id.Regulus, Id.Traveler);
        bot.LifePoints = 7000;
        duel.Fields[1].LifePoints = 8200;
        ClientCard future = LeaveHand(Id.Future, CardLocation.SpellZone, 2);
        BeginLink(future, Id.Future * 16);
        duel.SolvingChainIndex = 1;
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Eternity));
        ai.OnMove(Body(Id.Eternity, 1), 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        ai.OnChainSolved(1);
        FinishChain();
        foreach (int id in new[] { Id.Luminous, Id.Dragon, Id.Regulus, Id.Traveler })
            LeaveHand(id, CardLocation.Grave);
        ClientCard core = LeaveHand(Id.Core, CardLocation.MonsterZone, 2);
        duel.LastSummonPlayer = 0;
        duel.SummoningCards.Add(core);
        ai.OnSummoning();
        duel.SummoningCards.Clear();
        Disable(core);
        duel.Phase = DuelPhase.Main2;
        ai.OnNewPhase();
        // Only occupancy matters. Opposing zone zero mirrors our rightmost column.
        for (int i = 1; i < 5; i++)
            duel.AddCard(CardLocation.MonsterZone, 0, 1, i, (int)CardPosition.FaceDownDefence);
        duel.AddCard(CardLocation.SpellZone, 0, 1, closed ? 0 : 1, (int)CardPosition.FaceDownDefence);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        OfferExtra(menu, Id.Knight);
        OfferHandEffect(menu, Id.Convex, Id.Convex * 16);
        OfferHandEffect(menu, Id.Repair);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        if (closed)
        {
            Check(action.Action != Action.Activate || action.Index != 1,
                "Decline the Disablaster search when opposing back row closes the last column");
            return;
        }
        Check(action.Action == Action.Activate && action.Index == 1,
            "Use Repair Plant for Convex in Main Phase 2 with one mirrored column free");
        BeginLink(LeaveHand(Id.Repair, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        ClientCard fortress = Make(Id.Disablaster, CardLocation.Deck);
        var pick = ai.OnSelectCard(new[] { Make(Id.Core, CardLocation.Deck), fortress }, 1, 1, HintMsg.AddToHand, false);
        Check(pick.Single() == fortress, "Search Disablaster over a second Core after the normal summon");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void KnightAfterNegation()
    {
        Start(1, Id.Future, Id.EffectVeiler, Id.Regulus, Id.Convex, Id.Core);
        ClientCard future = LeaveHand(Id.Future, CardLocation.SpellZone);
        NegateWithAsh(future, Id.Future * 16);
        ClientCard core = LeaveHand(Id.Core, CardLocation.MonsterZone);
        BeginLink(core, Id.Core * 16);
        duel.SolvingChainIndex = 1;
        duel.NegatedChainIndexList.Add(1);
        Disable(core);
        ai.OnChainSolved(1);
        FinishChain();
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        OfferExtra(menu, Id.Knight);
        OfferHandEffect(menu, Id.Convex, Id.Convex * 16);
        Check(core.IsDisabled() && ai.OnSelectIdleCmd(menu).Action == Action.SpSummon,
            "Use disabled Core for Knight after Future and Core are negated");
        Check(ai.OnSelectCard(new[] { core }, 1, 1, HintMsg.LinkMaterial, false).Single() == core,
            "Commit only the offered Core to the recovery Link");
        RegulusAfterKnight(core);
    }

    private static void KnightLimits()
    {
        Start(1, Id.Nachster);
        LeaveHand(Id.Nachster, CardLocation.MonsterZone);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        OfferExtra(menu, Id.Knight);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.ToEndPhase, "Do not spend Nachster when Regulus is absent");

        Start(1, Id.Nachster, Id.Regulus, Id.Dragon);
        LeaveHand(Id.Nachster, CardLocation.MonsterZone);
        LeaveHand(Id.Dragon, CardLocation.Grave);
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true };
        OfferExtra(menu, Id.Knight);
        OfferHandEffect(menu, Id.Regulus, Id.Regulus * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Use an existing equip instead of converting Nachster");

        Start(3, Id.Nachster, Id.Regulus);
        LeaveHand(Id.Nachster, CardLocation.MonsterZone).CanDirectAttack = true;
        duel.Fields[1].LifePoints = 100;
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferExtra(menu, Id.Knight);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase, "Do not spend the direct attacker on a recovery Link");
    }

    private static void RepairForCore(int turn)
    {
        if (turn == 1)
        {
            Start(1, Id.Repair, Id.Bond, Id.AshBlossomJoyousSpring, Id.Nachster, Id.Jizukiru);
            LeaveHand(Id.Bond, CardLocation.Grave);
            ResolveFusion(Id.Bond, Id.Dawn);
        }
        else
            Start(3, Id.Repair, Id.Bond, Id.Traveler, Id.Nachster, Id.Jizukiru, Id.AshBlossomJoyousSpring);
        ClientCard nachster = LeaveHand(Id.Nachster, CardLocation.Grave);
        LeaveHand(Id.Jizukiru, CardLocation.Grave);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = turn == 3 };
        if (turn == 1)
        {
            OfferExtra(menu, Id.Knight);
            menu.SummonableCards.Add(bot.Hand.First(c => c.Id == Id.AshBlossomJoyousSpring));
        }
        else
        {
            LeaveHand(Id.AshBlossomJoyousSpring, CardLocation.Grave);
            OfferHandEffect(menu, Id.Traveler, Id.Traveler * 16);
        }
        OfferHandEffect(menu, Id.Repair);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        Check(nachster.CurrentCode == Id.Dragon && action.Action == Action.Activate && action.Index == menu.ActivableCards.Count - 1,
            "Use Repair Plant for an available normal summon on turn " + turn);
        BeginLink(LeaveHand(Id.Repair, CardLocation.SpellZone));
        Check(ai.OnSelectOption(new[] { Id.Repair * 16, Id.Repair * 16 + 1 }) == 0,
            "Choose the Repair Plant search before recycling");
        duel.SolvingChainIndex = 1;
        ClientCard core = Make(Id.Core, CardLocation.Deck);
        var pick = ai.OnSelectCard(new[] { Make(Id.Disablaster, CardLocation.Deck), core }, 1, 1, HintMsg.AddToHand, false);
        Check(pick.Single() == core, "Search Core before Disablaster when a normal summon remains");
        UpdateStats(core);
        duel.AddCard(CardLocation.Hand, core, 0, bot.Hand.Count, core.Position, core.Id);
        ai.OnMove(core, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        ai.OnChainSolved(1);
        FinishChain();
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = turn == 3 };
        menu.SummonableCards.Add(core);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Summon && !ai.HaveSelectedCards(),
            "Use the newly offered Core normal summon after Repair Plant");
    }

    private static ClientCard PayCore()
    {
        ClientCard core = LeaveHand(Id.Core, CardLocation.Grave);
        if (duel.Fields[1].GetMonsterCount() == 0)
        {
            duel.AddCard(CardLocation.MonsterZone, 69247929, 1, 0, (int)CardPosition.FaceUpAttack); // Gene-Warped Warwolf
            UpdateStats(duel.Fields[1].MonsterZone[0]);
        }
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.ActivableIndexes.Add(0);
        menu.ActivableCards.Add(core);
        menu.ActivableDescs.Add(Id.Core * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate && !ai.HaveSelectedCards(),
            "Activate graveyard Core on an empty field without committing a summon target");
        return BanishCore(core);
    }

    private static ClientCard BanishCore(ClientCard core)
    {
        duel.RemoveCard(CardLocation.Grave, core, 0, core.Sequence);
        duel.AddCard(CardLocation.Removed, core, 0, 0, core.Position, core.RawId);
        ai.OnMove(core, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
        return core;
    }

    private static ClientCard ResolveCore(int expected, string message, params int[] offered)
    {
        return ResolvePaidCore(PayCore(), expected, message, offered);
    }

    private static ClientCard ResolvePaidCore(ClientCard core, int expected, string message, params int[] offered)
    {
        BeginLink(core, Id.Core * 16 + 1);
        duel.SolvingChainIndex = 1;
        var cards = offered.Select(id => Make(id == Id.Luminous ? 66664204 : id, CardLocation.Deck)).ToArray();
        ClientCard pick = ai.OnSelectCard(cards, 1, 1, HintMsg.SpSummon, false).Single();
        Check(cards.Contains(pick) && pick.Id == expected && bot.Banished.Contains(core) && !ai.HaveSelectedCards(), message);
        UpdateStats(pick);
        duel.AddCard(CardLocation.MonsterZone, pick, 0, 0, pick.Position, pick.RawId);
        ai.OnMove(pick, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
        ai.OnChainSolved(1);
        FinishChain();
        return pick;
    }

    private static void CoreRecovery()
    {
        Start(4, Id.Core, Id.InfiniteImpermanence, Id.EffectVeiler);
        NegateWithAsh(PayCore(), Id.Core * 16 + 1);
        Check(bot.Banished.Single().Id == Id.Core && bot.GetMonsterCount() == 0 && !ai.HaveSelectedCards(),
            "Ash leaves Core banished and no speculative summon queued");
        duel.Turn = 6;
        ai.OnNewTurn();
        ai.OnNewPhase();
        BeginLink(Body(Id.Core, 0), Id.Core * 16);
        duel.SolvingChainIndex = 1;
        ClientCard realm = Make(Id.Realm, CardLocation.Deck);
        Check(ai.OnSelectCard(new[] { Make(Id.Emergency, CardLocation.Deck), realm }, 1, 1, HintMsg.AddToHand, false).Single() == realm,
            "The next mandatory field Core search still finds Realm");
        ai.OnChainSolved(1);
        FinishChain();

        Start(4, Id.Core, Id.InfiniteImpermanence, Id.EffectVeiler);
        ClientCard luminous = ResolveCore(Id.Luminous, "Choose Luminous over Nachster without a revival target",
            Id.Nachster, Id.Dragon, Id.Luminous);
        duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        Check(ai.OnSelectIdleCmd(duel.MainPhase).Action == Action.ToBattlePhase,
            "Enter battle with the recovered attacker");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        duel.BattlePhase.AttackableCards.Add(luminous);
        Check(luminous.Attack == 2100 && ai.OnSelectBattleCmd(duel.BattlePhase).Action == BattlePhaseAction.BattleAction.Attack,
            "Attack OldSchool's 2000 ATK Warwolf with Luminous");

        Start(4, Id.Core, Id.InfiniteImpermanence, Id.EffectVeiler);
        ResolveCore(Id.Luminous, "Keep Luminous when the summon list is reversed", Id.Luminous, Id.Dragon, Id.Nachster);
        Start(4, Id.Core, Id.Luminous, Id.Luminous, Id.EffectVeiler);
        LeaveHand(Id.Luminous, CardLocation.Removed);
        LeaveHand(Id.Luminous, CardLocation.Removed);
        ResolveCore(Id.Dragon, "Use Cyber Dragon when both Luminous copies are banished", Id.Nachster, Id.Dragon);
    }

    private static void CoreAfterNachster(bool nextTurn)
    {
        Start(4, Id.Core, Id.Nachster, Id.Dragon, Id.EffectVeiler);
        ClientCard dragon = LeaveHand(Id.Dragon, CardLocation.Grave);
        ClientCard spent = LeaveHand(Id.Nachster, CardLocation.MonsterZone);
        BeginLink(spent, Id.Nachster * 16 + 1);
        duel.SolvingChainIndex = 1;
        duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(1);
        FinishChain();
        duel.RemoveCard(CardLocation.MonsterZone, spent, 0, spent.Sequence);
        duel.AddCard(CardLocation.Grave, spent, 0, 0, spent.Position, spent.RawId);
        ai.OnMove(spent, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
        if (!nextTurn)
        {
            ResolveCore(Id.Luminous, "A negated Nachster revival is spent for the turn", Id.Nachster, Id.Luminous);
            return;
        }
        duel.Turn = 6;
        ai.OnNewTurn();
        ai.OnNewPhase();
        ClientCard nachster = ResolveCore(Id.Nachster, "Restore Nachster priority with a live target next turn",
            Id.Luminous, Id.Nachster, Id.Dragon);
        Check(ai.OnSelectEffectYn(nachster, Id.Nachster * 16 + 1)
            && ai.OnSelectCard(new[] { dragon }, 1, 1, HintMsg.SpSummon, false).Single() == dragon && !ai.HaveSelectedCards(),
            "Target the offered 2100 ATK Machine for the revived line");
    }

    private static void RampageTargets(bool chain)
    {
        Start(2, Id.Herz, Id.Luminous, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence,
            Id.EffectVeiler, Id.CalledByTheGrave);
        ClientCard rampage;
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Id.Rampage));
        duel.AddCard(CardLocation.SpellZone, 0, 1, 1, (int)CardPosition.FaceDownDefence);
        duel.AddCard(CardLocation.SpellZone, 0, 1, 2, (int)CardPosition.FaceDownDefence);
        ClientCard left = duel.Fields[1].SpellZone[1];
        ClientCard right = duel.Fields[1].SpellZone[2];
        ClientCard[] offered;
        if (chain)
        {
            ClientCard luminous = LeaveHand(Id.Luminous, CardLocation.MonsterZone);
            BeginLink(luminous, Id.Luminous * 16 + 1);
            duel.SolvingChainIndex = 1;
            ClientCard material = LeaveHand(Id.Herz, CardLocation.Grave);
            duel.RemoveCard(CardLocation.MonsterZone, luminous, 0, luminous.Sequence);
            duel.AddCard(CardLocation.Grave, luminous, 0, 0, luminous.Position, luminous.RawId);
            ai.OnMove(luminous, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
            rampage = Body(Id.Rampage, 2);
            ai.OnMove(rampage, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
            ai.OnChainSolved(1);
            FinishChain();
            // Both triggers are offered. Save Herz for the Core recovery after the mill.
            Check(ai.OnSelectChain(new[] { material, rampage }, new[] { Id.Herz * 16 + 2, 0 },
                new[] { false, false }, 32896) == 1, "Use Rampage first when Herz is also offered");
            offered = new[] { left, right };
        }
        else
        {
            Body(Id.Wurm, 0);
            Body(Id.Regulus, 1);
            rampage = Body(Id.Rampage, 2);
            ClientCard equip = LeaveHand(Id.Herz, CardLocation.SpellZone, 2);
            Check(ai.OnSelectEffectYn(rampage, -1), "Accept Rampage's optional back row removal");
            offered = new[] { equip, right, left };
        }
        BeginLink(rampage);
        var targets = ai.OnSelectCard(offered, 1, 2, HintMsg.Destroy, false);
        Check(targets.Count == 2 && targets.Contains(left) && targets.Contains(right) && !ai.HaveSelectedCards(),
            chain ? "Target both unidentified opposing sets after the Luminous Fusion"
                : "Select both reordered opposing sets and spare the equipped Herz");
        duel.SolvingChainIndex = 1;
        duel.RemoveCard(CardLocation.SpellZone, left, 1, left.Sequence);
        duel.RemoveCard(CardLocation.SpellZone, right, 1, right.Sequence);
        ai.OnChainSolved(1);
        FinishChain();

        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.ActivableIndexes.Add(0);
        menu.ActivableCards.Add(rampage);
        menu.ActivableDescs.Add(0);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Use Rampage's ignition after clearing the back row");
        BeginLink(rampage);
        duel.SolvingChainIndex = 1;
        ClientCard herz = Make(Id.Herz, CardLocation.Deck);
        ClientCard core = Make(Id.Core, CardLocation.Deck);
        ClientCard nachster = Make(Id.Nachster, CardLocation.Deck);
        ClientCard light = Make(66664204, CardLocation.Deck); // Luminous Overframe
        var sent = ai.OnSelectCard(new[] { nachster, core, light, herz }, 1, 2, HintMsg.ToGrave, false);
        Check(sent.Count == 2 && sent.Contains(chain ? herz : nachster) && sent.Contains(chain ? core : light),
            chain ? "Send Herz and Core for recovery" : "Send Luminous and Nachster for Nova");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void RampageLimits()
    {
        Start(2, Id.Realm);
        ClientCard rampage = Body(Id.Rampage, 2);
        ClientCard realm = LeaveHand(Id.Realm, CardLocation.SpellZone);
        Check(!ai.OnSelectEffectYn(rampage, -1)
            && ai.OnSelectChain(new[] { rampage }, new[] { 0 }, new[] { false }, 0) == -1 && !ai.HaveSelectedCards(),
            "Decline both trigger prompts when only our Realm could be destroyed");
        duel.AddCard(CardLocation.SpellZone, 0, 1, 1, (int)CardPosition.FaceDownDefence);
        ClientCard set = duel.Fields[1].SpellZone[1];
        BeginLink(rampage);
        Check(ai.OnSelectCard(new[] { realm, set }, 1, 2, HintMsg.Destroy, false).Single() == set,
            "Leave the optional second target unused when it would be our Realm");
        FinishChain();
        duel.AddCard(CardLocation.SpellZone, 30241314, 1, 2, (int)CardPosition.FaceUpAttack); // Macro Cosmos
        ClientCard macro = duel.Fields[1].SpellZone[2];
        BeginLink(rampage);
        var offered = new[] { set, realm, macro };
        Check(ai.OnSelectCard(offered, 1, 1, HintMsg.Destroy, false).Single() == macro,
            "Respect a one-target cap and remove the public floodgate first");
        FinishChain();
        Check(ai.OnSelectCard(offered, 1, 2, HintMsg.Destroy, false).Single() == set,
            "A retired Rampage link cannot expand an unrelated destruction prompt");
        ClientCard enemy = Make(Id.Rampage, CardLocation.MonsterZone);
        enemy.Controller = 1;
        BeginLink(enemy);
        Check(ai.OnSelectCard(offered, 1, 2, HintMsg.Destroy, false).Single() == set,
            "Leave an opposing Rampage link to normal selection");
        FinishChain();
    }

    private static void LuminousMaterials(int sets)
    {
        Start(2, Id.Luminous, Id.Dragon, Id.Herz, Id.AshBlossomJoyousSpring,
            sets == 3 ? Id.Luminous : Id.InfiniteImpermanence, Id.EffectVeiler);
        for (int i = 0; i < sets; ++i)
            duel.AddCard(CardLocation.SpellZone, 0, 1, i, (int)CardPosition.FaceDownDefence);
        if (sets == 2)
            LeaveHand(Id.InfiniteImpermanence, CardLocation.SpellZone).Position = (int)CardPosition.FaceDownDefence;
        ClientCard luminous = LeaveHand(Id.Luminous, CardLocation.MonsterZone);
        ClientCard dragon = bot.Hand.Single(c => c.Id == Id.Dragon);
        ClientCard herz = bot.Hand.Single(c => c.Id == Id.Herz);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.ActivableIndexes.Add(0);
        menu.ActivableCards.Add(luminous);
        menu.ActivableDescs.Add(Id.Luminous * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Use Luminous's Fusion effect with " + sets + " opposing sets");
        BeginLink(luminous, Id.Luminous * 16 + 1);
        duel.SolvingChainIndex = 1;
        var fusions = bot.ExtraDeck.Where(c => c.IsCode(Id.Dawn, Id.Eternity, Id.Rampage)).Reverse().ToArray();
        ClientCard fusion = ai.OnSelectCard(fusions, 1, 1, HintMsg.SpSummon, false).Single();
        Check(fusions.Contains(fusion) && fusion.Id == Id.Rampage, "Choose an offered Rampage over Dawn and Eternity");

        // The script fixes Luminous as material. Each forward offer supplies one more card.
        var materials = bot.Hand.Where(c => c.IsCode(Id.Dragon, Id.Herz, Id.Luminous)).ToArray();
        if (sets != 0) Array.Reverse(materials);
        Check(ai.OnSelectCard(materials, 1, 1, HintMsg.FusionMaterial, false).Single() == dragon,
            "Contribute the required Cyber Dragon regardless of offer order");
        var rest = materials.Where(c => c != dragon).ToArray();
        var extra = ai.OnSelectCard(rest, 0, 1, HintMsg.FusionMaterial, true);
        if (sets == 3)
        {
            Check(extra.Count == 1 && rest.Contains(extra[0]), "Use a third material to reach a third opposing set");
            var last = rest.Where(c => c != extra[0]).ToArray();
            Check(ai.OnSelectCard(last, 0, 1, HintMsg.FusionMaterial, true).Count == 0,
                "A fourth material would not clear another opposing card");
        }
        else
            Check(rest.Single() == herz && extra.Count == 0,
                "Keep Herz when two materials cover " + sets + " opposing sets");
        ai.OnChainSolved(1);
        FinishChain();
        Check(!ai.HaveSelectedCards() && ai.OnSelectCard(new[] { herz, dragon }, 1, 1, HintMsg.FusionMaterial, false).Single() == herz,
            "The completed Fusion leaves no material preference for an unrelated prompt");
    }

    private static ClientCard FusionOrDiscard(ClientCard luminous, bool reverse)
    {
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        if (!reverse) OfferHandEffect(menu, Id.Nachster, Id.Nachster * 16);
        if (luminous != null)
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableCards.Add(luminous);
            menu.ActivableDescs.Add(Id.Luminous * 16 + 1);
        }
        if (reverse) OfferHandEffect(menu, Id.Nachster, Id.Nachster * 16);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        return action.Action == Action.Activate ? menu.ActivableCards[action.Index] : null;
    }

    private static void LuminousBeforeNachster(bool reverse)
    {
        Start(2, Id.Luminous, Id.Nachster, Id.Herz, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence, Id.EffectVeiler);
        ClientCard luminous = LeaveHand(Id.Luminous, CardLocation.MonsterZone);
        ClientCard nachster = bot.Hand.Single(c => c.Id == Id.Nachster);
        ClientCard herz = bot.Hand.Single(c => c.Id == Id.Herz);
        Check(FusionOrDiscard(luminous, reverse) == luminous && !ai.HaveSelectedCards(),
            "Choose Luminous before a Nachster discard with no revival target" + (reverse ? " in reversed order" : ""));
        BeginLink(luminous, Id.Luminous * 16 + 1);
        duel.SolvingChainIndex = 1;
        if (reverse)
        {
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(1);
            FinishChain();
            Check(FusionOrDiscard(null, false) == nachster,
                "Use the remaining Nachster offer when the Luminous ignition was negated");
            Check(ai.OnSelectCard(new[] { bot.Hand.Last(), herz }, 1, 1, HintMsg.Discard, false).Single() == herz,
                "Commit the discard only after the Fusion failed");
            return;
        }
        ClientCard rampage = bot.ExtraDeck.First(c => c.Id == Id.Rampage);
        ClientCard dawn = bot.ExtraDeck.Single(c => c.Id == Id.Dawn);
        Check(ai.OnSelectCard(new[] { dawn, rampage }, 1, 1, HintMsg.SpSummon, false).Single() == rampage
            && ai.OnSelectCard(new[] { herz, nachster }, 1, 1, HintMsg.FusionMaterial, false).Single() == nachster
            && ai.OnSelectCard(new[] { herz }, 0, 1, HintMsg.FusionMaterial, true).Count == 0,
            "Fuse with Nachster and save Herz for the Core recovery");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void NachsterRevival(int discard)
    {
        Start(2, Id.Luminous, Id.Nachster, discard, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence,
            discard == Id.Herz ? Id.Dragon : Id.EffectVeiler);
        ClientCard luminous = LeaveHand(Id.Luminous, CardLocation.MonsterZone);
        ClientCard target = discard == Id.Herz ? LeaveHand(Id.Dragon, CardLocation.Grave) : null;
        ClientCard nachster = bot.Hand.Single(c => c.Id == Id.Nachster);
        ClientCard cost = bot.Hand.Single(c => c.Id == discard);
        Check(FusionOrDiscard(luminous, true) == nachster
            && ai.OnSelectCard(new[] { bot.Hand.First(c => c.Id == Id.AshBlossomJoyousSpring), cost },
                1, 1, HintMsg.Discard, false).Single() == cost,
            "Keep Nachster's live revival when discarding " + cost.Name);
        LeaveHand(discard, CardLocation.Grave);
        BeginLink(nachster, Id.Nachster * 16);
        duel.SolvingChainIndex = 1;
        LeaveHand(Id.Nachster, CardLocation.MonsterZone, 1);
        ai.OnChainSolved(1);
        FinishChain();
        target = target ?? cost;
        Check(ai.OnSelectEffectYn(nachster, Id.Nachster * 16 + 1)
            && ai.OnSelectCard(new[] { target }, 1, 1, HintMsg.SpSummon, false).Single() == target && !ai.HaveSelectedCards(),
            "Select the available 2100 ATK Machine after paying Nachster's cost");
    }

    private static void MirrorForceResponses(bool controls)
    {
        Start(2);
        duel.Phase = DuelPhase.BattleStart;
        ai.OnNewPhase();
        ClientCard wurm = Body(Id.Wurm, 1);
        ClientCard rampage = Body(Id.Rampage, 2);
        ClientCard regulus = Body(Id.Regulus, 3);
        ClientCard little = Body(Id.Little, 6);
        duel.AddCard(CardLocation.MonsterZone, 69247929, 1, 2, (int)CardPosition.FaceUpAttack); // Gene-Warped Warwolf
        ClientCard warwolf = duel.Fields[1].MonsterZone[2];
        UpdateStats(warwolf);
        bot.BattlingMonster = rampage;
        duel.Fields[1].BattlingMonster = warwolf;
        int banish = Id.Little * 16 + 1;
        int negate = Id.Regulus * 16 + 1;
        var offers = new[] { little, regulus };
        var effects = new[] { banish, negate };
        var optional = new[] { false, false };
        duel.AddCard(CardLocation.SpellZone, 44095762, 1, 1, (int)CardPosition.FaceUpAttack); // Mirror Force
        ClientCard mirror = duel.Fields[1].SpellZone[1];
        BeginLink(mirror);
        if (controls)
        {
            ClientCard infinity = Body(Id.Infinity, 4);
            infinity.RawOverlays.Add(Id.Nova);
            Check(ai.OnSelectChain(new[] { little, regulus, infinity }, new[] { banish, negate, 0 },
                new[] { false, false, false }, 0) == 2, "Use Infinity's offered negate before spending Regulus");
            bot.MonsterZone[4] = null;
            Check(ai.OnSelectChain(new[] { little }, new[] { banish }, new[] { false }, 0) == 0,
                "Keep S:P available when no Regulus response is offered");
            FinishChain();
            wurm.Position = rampage.Position = (int)CardPosition.FaceUpDefence;
            bot.BattlingMonster = regulus;
            BeginLink(mirror);
            Check(ai.OnSelectChain(offers, effects, optional, 0) == 0,
                "Keep S:P priority when the other two Machines are in defense");
            FinishChain();
            return;
        }
        Check(ai.OnSelectChain(offers, effects, optional, 0) == 1 && !ai.HaveSelectedCards(),
            "Negate the revealed Mirror Force with Regulus before S:P can leave the other attackers exposed");
        Check(ai.OnSelectChain(new[] { regulus, little }, new[] { negate, banish }, optional, 0) == 0,
            "Use the reversed Regulus response index");
        Check(ai.OnSelectCard(new[] { regulus }, 1, 1, HintMsg.ToGrave, false).Single() == regulus
            && !ai.HaveSelectedCards(), "Pay with the only offered Therion without leftover S:P targets");
        duel.RemoveCard(CardLocation.MonsterZone, regulus, 0, regulus.Sequence);
        duel.AddCard(CardLocation.Grave, regulus, 0, 0, regulus.Position, regulus.RawId);
        ai.OnMove(regulus, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
        BeginLink(regulus, negate);
        Check(ai.OnSelectChain(new[] { little }, new[] { banish }, new[] { false }, 0) == -1,
            "Do not respond to our own Regulus link with S:P");
        duel.SolvingChainIndex = 2;
        ai.OnChainSolved(2);
        duel.NegatedChainIndexList.Add(1);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();

        duel.Turn = 4;
        ai.OnNewTurn();
        ai.OnNewPhase();
        duel.RemoveCard(CardLocation.Grave, regulus, 0, regulus.Sequence);
        duel.AddCard(CardLocation.MonsterZone, regulus, 0, 3, regulus.Position, regulus.RawId);
        duel.RemoveCard(CardLocation.SpellZone, mirror, 1, mirror.Sequence);
        duel.AddCard(CardLocation.SpellZone, 56120475, 1, 1, (int)CardPosition.FaceUpAttack); // Sakuretsu Armor
        BeginLink(duel.Fields[1].SpellZone[1]);
        duel.ChainTargetOnly.Add(rampage);
        Check(ai.OnSelectChain(offers, effects, optional, 0) == 0,
            "Sakuretsu Armor targets one attacker and leaves the normal response order intact");
        FinishChain();
    }

    private static Action OfferLuminous(ClientCard luminous, ClientCard normal = null)
    {
        var menu = duel.MainPhase = new MainPhase
        {
            CanEndPhase = true,
            CanBattlePhase = duel.Turn > 1 && duel.Phase == DuelPhase.Main1
        };
        menu.ActivableIndexes.Add(0);
        menu.ActivableCards.Add(luminous);
        menu.ActivableDescs.Add(Id.Luminous * 16 + 1);
        if (normal != null) menu.SummonableCards.Add(normal);
        return ai.OnSelectIdleCmd(menu).Action;
    }

    private static void BattleBeforeDawn(bool recovery)
    {
        ClientCard luminous;
        if (recovery)
        {
            Start(7, Id.Core, Id.Herz, Id.Realm, Id.AshBlossomJoyousSpring, Id.Night,
                Id.Cyberload, Id.InfiniteImpermanence, Id.InfiniteImpermanence, Id.CalledByTheGrave);
            bot.LifePoints = 3000;
            int slot = 0;
            foreach (int id in new[] { Id.Cyberload, Id.InfiniteImpermanence, Id.InfiniteImpermanence, Id.CalledByTheGrave })
                LeaveHand(id, CardLocation.SpellZone, slot++).Position = (int)CardPosition.FaceDownDefence;
            LeaveHand(Id.Night, CardLocation.SpellZone, 4);
            luminous = ResolveCore(Id.Luminous, "Recover Luminous with Clockwork Night and a full back row",
                Id.Nachster, Id.Luminous, Id.Dragon);
            UpdateStats(luminous, 2600);
            UpdateStats(duel.Fields[1].MonsterZone[0], 1500);
        }
        else
        {
            Start(2, Id.Luminous, Id.Herz, Id.Herz, Id.AshBlossomJoyousSpring, Id.AshBlossomJoyousSpring, Id.EffectVeiler);
            luminous = LeaveHand(Id.Luminous, CardLocation.MonsterZone);
            duel.AddCard(CardLocation.MonsterZone, 69247929, 1, 0, (int)CardPosition.FaceUpAttack); // Gene-Warped Warwolf
            UpdateStats(duel.Fields[1].MonsterZone[0]);
        }
        ClientCard warwolf = duel.Fields[1].MonsterZone[0];
        ClientCard herz = bot.Hand.First(c => c.Id == Id.Herz);
        Check(OfferLuminous(luminous, herz) == Action.Summon && !ai.HaveSelectedCards(),
            "Preserve Luminous's attack instead of making Dawn before battle on turn " + duel.Turn);
        LeaveHand(Id.Herz, CardLocation.MonsterZone, 1);
        duel.LastSummonPlayer = 0;
        duel.SummoningCards.Add(herz);
        ai.OnSummoning();
        duel.SummoningCards.Clear();
        Check(OfferLuminous(luminous) == Action.ToBattlePhase, "Retain the attack after normal summoning Herz");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        duel.BattlePhase.AttackableCards.Add(herz);
        luminous.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 1;
        duel.BattlePhase.AttackableCards.Add(luminous);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 1
            && ai.OnSelectCard(new[] { warwolf }, 1, 1, HintMsg.AttackTarget, false).Single() == warwolf,
            "Attack Warwolf at " + warwolf.Attack + " ATK with " + luminous.Attack + " ATK Luminous");
        luminous.Attacked = true;
        duel.RemoveCard(CardLocation.MonsterZone, warwolf, 1, warwolf.Sequence);
        duel.AddCard(CardLocation.Grave, warwolf, 1, 0, warwolf.Position, warwolf.RawId);
        ai.OnMove(warwolf, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
        duel.Phase = DuelPhase.Main2;
        ai.OnNewPhase();
        Check(OfferLuminous(luminous) == Action.Activate, "Fuse after combat with Herz on the field");
        BeginLink(luminous, Id.Luminous * 16 + 1);
        duel.SolvingChainIndex = 1;
        ClientCard dawn = bot.ExtraDeck.Single(c => c.Id == Id.Dawn);
        ClientCard rampage = bot.ExtraDeck.First(c => c.Id == Id.Rampage);
        // The extra Herz in hand is offered before the already exposed field copy.
        var partners = bot.Hand.Where(c => c.Id == Id.Herz).Concat(new[] { herz }).ToArray();
        Check(ai.OnSelectCard(new[] { rampage, dawn }, 1, 1, HintMsg.SpSummon, false).Single() == dawn
            && ai.OnSelectCard(new[] { luminous }, 1, 1, HintMsg.FusionMaterial, false).Single() == luminous
            && ai.OnSelectCard(partners, 1, 1, HintMsg.FusionMaterial, false).Single() == herz,
            "Complete the delayed Dawn material prompts with Luminous and the summoned Herz");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void DawnTimingLimits()
    {
        Start(1, Id.Luminous, Id.Herz, Id.Herz);
        Check(OfferLuminous(LeaveHand(Id.Luminous, CardLocation.MonsterZone)) == Action.Activate,
            "Use the available Fusion on turn one");
        Start(2, Id.Luminous, Id.Herz);
        duel.AddCard(CardLocation.MonsterZone, 69247929, 1, 0, (int)CardPosition.FaceUpAttack);
        UpdateStats(duel.Fields[1].MonsterZone[0]);
        Check(OfferLuminous(LeaveHand(Id.Luminous, CardLocation.MonsterZone)) == Action.Activate,
            "A live Rampage starter still takes priority over attacking Warwolf");
        Start(2, Id.Luminous, Id.Herz, Id.Herz);
        ClientCard luminous = LeaveHand(Id.Luminous, CardLocation.MonsterZone);
        duel.AddCard(CardLocation.MonsterZone, 6631034, 1, 0, (int)CardPosition.FaceUpAttack); // Frostosaurus
        UpdateStats(duel.Fields[1].MonsterZone[0]);
        Check(OfferLuminous(luminous) == Action.Activate, "Make Dawn before combat against a stronger monster");
        duel.AddCard(CardLocation.MonsterZone, 69247929, 1, 0, (int)CardPosition.FaceUpAttack);
        UpdateStats(duel.Fields[1].MonsterZone[0]);
        duel.AddCard(CardLocation.SpellZone, 0, 1, 2, (int)CardPosition.FaceDownDefence);
        Check(OfferLuminous(luminous) == Action.Activate, "Keep Dawn protection when the opponent has an unknown set");
    }

    private static void LuminousDisable(int starter, int other, bool reverse, bool unlock)
    {
        Start(2, Id.Luminous, starter, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence,
            Id.EffectVeiler, Id.CalledByTheGrave);
        ClientCard luminous = LeaveHand(Id.Luminous, CardLocation.MonsterZone, 2);
        duel.AddCard(CardLocation.MonsterZone, 83104731, 1, 0, (int)CardPosition.FaceUpAttack); // Ancient Gear Golem
        duel.AddCard(CardLocation.MonsterZone, other, 1, 1, (int)CardPosition.FaceUpAttack);
        ClientCard golem = duel.Fields[1].MonsterZone[0];
        ClientCard target = duel.Fields[1].MonsterZone[1];
        UpdateStats(golem);
        UpdateStats(target);
        var offers = reverse ? new[] { target, golem } : new[] { golem, target };
        int disable = Id.Luminous * 16;
        Check(ai.OnSelectEffectYn(luminous, disable) && !ai.HaveSelectedCards(),
            "Accept Luminous's summon trigger without guessing a target");
        BeginLink(luminous, disable);
        ClientCard chosen = ai.OnSelectCard(offers, 1, 1, HintMsg.Disable, false).Single();
        Check(chosen == (unlock ? target : golem) && !ai.HaveSelectedCards(),
            unlock ? "Disable " + target.Name + " before searching with " + bot.Hand[0].Name
                : "Keep the higher ATK target when disabling " + target.Name + " would not enable a search");
        duel.SolvingChainIndex = 1;
        Disable(chosen);
        ai.OnChainSolved(1);
        FinishChain();
        if (starter != Id.Emergency || !unlock) return;

        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferHandEffect(menu, Id.Emergency);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Use Cyber Emergency after the search lock is disabled");
        BeginLink(LeaveHand(Id.Emergency, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        ClientCard core = Make(Id.Core, CardLocation.Deck);
        Check(ai.OnSelectCard(new[] { Make(Id.Dragon, CardLocation.Deck), core }, 1, 1, HintMsg.AddToHand, false).Single() == core,
            "Resolve the newly available search for Core");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void LuminousDisableLimits()
    {
        const int raiOh = 71564252; // Thunder King Rai-Oh
        const int colossus = 15291624; // Thunder Dragon Colossus
        LuminousDisable(Id.Emergency, raiOh, false, true);
        LuminousDisable(Id.Emergency, raiOh, true, true);
        LuminousDisable(Id.Core, colossus, true, true);
        LuminousDisable(Id.Realm, raiOh, false, true);
        LuminousDisable(Id.Bond, raiOh, true, false);
        LuminousDisable(Id.Emergency, 30190809, true, false); // Gear Golem the Moving Fortress

        Start(2, Id.Luminous, Id.Emergency, Id.Herz);
        ClientCard luminous = LeaveHand(Id.Luminous, CardLocation.MonsterZone);
        duel.AddCard(CardLocation.MonsterZone, 83104731, 1, 0, (int)CardPosition.FaceUpAttack);
        duel.AddCard(CardLocation.MonsterZone, raiOh, 1, 1, (int)CardPosition.FaceUpAttack);
        ClientCard golem = duel.Fields[1].MonsterZone[0];
        ClientCard blocker = duel.Fields[1].MonsterZone[1];
        UpdateStats(golem);
        UpdateStats(blocker);
        var offers = new[] { golem, blocker };
        // Negative ownership checks. Only the trigger's targeting window may reprioritize the offer.
        BeginLink(luminous, Id.Luminous * 16 + 1);
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.Disable, false).Single() == golem,
            "Do not attach a disable preference to Luminous's Fusion ignition");
        FinishChain();
        BeginLink(luminous, Id.Luminous * 16);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.Disable, false).Single() == golem,
            "The activation target policy does not run during resolution");
        FinishChain();
        Check(ai.OnSelectCard(offers, 1, 1, HintMsg.Disable, false).Single() == golem && !ai.HaveSelectedCards(),
            "Leave unrelated targets alone after the Luminous chain ends");
    }

    private static void BondRampageMaterials(bool attacker, int sets)
    {
        Start(2, Id.Bond, Id.Luminous, Id.Luminous, Id.Wurm, Id.Night, attacker ? Id.AshBlossomJoyousSpring : Id.Core);
        for (int i = 0; i < sets; ++i)
            duel.AddCard(CardLocation.SpellZone, 0, 1, i, (int)CardPosition.FaceDownDefence);
        ClientCard chimera = Body(Id.Chimera, 0);
        LeaveHand(Id.Night, CardLocation.Grave);
        BeginLink(chimera, Id.Chimera * 16);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        ClientCard wurm = LeaveHand(Id.Wurm, CardLocation.Grave);
        ClientCard light = LeaveHand(Id.Luminous, CardLocation.Grave);
        ClientCard spare = LeaveHand(Id.Luminous, attacker ? CardLocation.MonsterZone : CardLocation.Grave, 1);
        var pool = attacker ? new[] { spare, wurm, light }
            : new[] { wurm, light, LeaveHand(Id.Core, CardLocation.Grave), spare };
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferHandEffect(menu, Id.Bond);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Use Power Bond after Chimera resolves");
        BeginLink(LeaveHand(Id.Bond, CardLocation.SpellZone, 1));
        duel.SolvingChainIndex = 1;
        var fusions = bot.ExtraDeck.Where(c => c.IsCode(Id.Rampage, Id.Dawn, Id.Eternity)).ToArray();
        Check(ai.OnSelectCard(fusions, 1, 1, HintMsg.SpSummon, false).Single().Id == Id.Rampage,
            "Choose Rampage for Power Bond before selecting materials");
        // Unlike the Luminous ignition, Power Bond starts with no fixed material.
        var remaining = pool.ToList();
        for (int i = 0; i < 2; ++i)
        {
            ClientCard pick = ai.OnSelectCard(remaining, 1, 1, HintMsg.FusionMaterial, false).Single();
            Check(remaining.Remove(pick) && pick.Location == CardLocation.Grave,
                "Use a distinct offered graveyard card for required material " + (i + 1));
        }
        if (attacker)
            Check(remaining.Single() == spare, "Keep the attacking Luminous by using the graveyard Luminous and Wurm");
        if (sets == 3)
        {
            ClientCard third = ai.OnSelectCard(remaining, 0, 1, HintMsg.FusionMaterial, true).Single();
            Check(remaining.Remove(third), "Use a third Power Bond material to clear a third opposing set");
        }
        Check(ai.OnSelectCard(remaining, 0, 1, HintMsg.FusionMaterial, true).Count == 0 && !ai.HaveSelectedCards(),
            "Finish Power Bond without spending further materials against " + sets + " opposing sets");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void CoreUnderWinda(bool present, bool disabled)
    {
        Start(4, Id.Core, Id.Dragon, Id.InfiniteImpermanence, Id.EffectVeiler);
        ClientCard dragon = LeaveHand(Id.Dragon, CardLocation.Grave);
        ClientCard winda = null;
        if (present)
        {
            duel.AddCard(CardLocation.MonsterZone, 94977269, 1, 1, (int)CardPosition.FaceUpAttack); // El Shaddoll Winda
            winda = duel.Fields[1].MonsterZone[1];
            UpdateStats(winda);
            if (disabled) Disable(winda);
        }
        bool limited = present && !disabled;
        ClientCard summoned = ResolveCore(limited ? Id.Luminous : Id.Nachster,
            limited ? "Use Core's one allowed summon for Luminous against Winda"
                : present ? "A disabled Winda leaves Nachster's revival live" : "Choose Nachster without a summon limit",
            Id.Herz, Id.Nachster, Id.Luminous, Id.Dragon, Id.Core);
        Check(bot.Graveyard.Contains(dragon) && bot.Banished.Single().Id == Id.Core,
            "Core's cost leaves the 2100 ATK Dragon in the graveyard");
        if (!limited)
        {
            Check(ai.OnSelectEffectYn(summoned, Id.Nachster * 16 + 1)
                && ai.OnSelectCard(new[] { dragon }, 1, 1, HintMsg.SpSummon, false).Single() == dragon
                && !ai.HaveSelectedCards(), "Target Dragon for the unrestricted follow-up summon");
            return;
        }
        int disable = Id.Luminous * 16;
        Check(ai.OnSelectEffectYn(summoned, disable), "Use Luminous's disable trigger after Core consumes the summon allowance");
        BeginLink(summoned, disable);
        Check(ai.OnSelectCard(new[] { winda }, 1, 1, HintMsg.Disable, false).Single() == winda
            && !ai.HaveSelectedCards(), "Target the sole active Winda without requiring another Special Summon");
        duel.SolvingChainIndex = 1;
        Disable(winda);
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void WindaBeforeFusion(bool partner, bool fusion, bool reverse)
    {
        Start(4, Id.Core, Id.Dragon, partner ? Id.Herz : Id.InfiniteImpermanence, Id.EffectVeiler);
        LeaveHand(Id.Dragon, CardLocation.Grave);
        if (!fusion)
            foreach (ClientCard card in bot.ExtraDeck.Where(c => c.IsCode(Id.Dawn, Id.Rampage)).ToArray())
                bot.ExtraDeck.Remove(card);
        duel.AddCard(CardLocation.MonsterZone, 94977269, 1, 1, (int)CardPosition.FaceUpAttack); // El Shaddoll Winda
        duel.AddCard(CardLocation.MonsterZone, 83104731, 1, 2, (int)CardPosition.FaceUpAttack); // Ancient Gear Golem
        ClientCard winda = duel.Fields[1].MonsterZone[1];
        ClientCard golem = duel.Fields[1].MonsterZone[2];
        UpdateStats(winda);
        UpdateStats(golem);
        ClientCard luminous = ResolveCore(Id.Luminous, "Summon Luminous with Winda and Ancient Gear Golem present",
            Id.Herz, Id.Nachster, Id.Luminous, Id.Dragon, Id.Core);
        int disable = Id.Luminous * 16;
        Check(ai.OnSelectEffectYn(luminous, disable), "Use Luminous's trigger after Core consumes the allowed summon");
        BeginLink(luminous, disable);
        var offers = reverse ? new[] { winda, golem } : new[] { golem, winda };
        ClientCard chosen = ai.OnSelectCard(offers, 1, 1, HintMsg.Disable, false).Single();
        bool live = partner && fusion;
        Check(chosen == (live ? winda : golem) && !ai.HaveSelectedCards(),
            live ? "Disable Winda over the 3000 ATK Golem to enable a Fusion with Herz"
                : partner ? "Keep Golem priority without an available two-material Fusion"
                : "Keep Golem priority without a Fusion partner");
        duel.SolvingChainIndex = 1;
        Disable(chosen);
        ai.OnChainSolved(1);
        FinishChain();
        if (!live) return;

        Check(OfferLuminous(luminous) == Action.Activate, "Activate the newly available Luminous Fusion");
        BeginLink(luminous, Id.Luminous * 16 + 1);
        duel.SolvingChainIndex = 1;
        ClientCard dawn = bot.ExtraDeck.Single(c => c.Id == Id.Dawn);
        ClientCard rampage = bot.ExtraDeck.First(c => c.Id == Id.Rampage);
        ClientCard herz = bot.Hand.Single(c => c.Id == Id.Herz);
        Check(ai.OnSelectCard(new[] { rampage, dawn }, 1, 1, HintMsg.SpSummon, false).Single() == dawn
            && ai.OnSelectCard(new[] { luminous }, 1, 1, HintMsg.FusionMaterial, false).Single() == luminous
            && ai.OnSelectCard(new[] { herz }, 1, 1, HintMsg.FusionMaterial, false).Single() == herz,
            "Choose Dawn with Luminous and the offered Herz after Winda is disabled");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void WindaBeforeWurm(bool fromHand, bool macro)
    {
        // Turn eight, end-two 02. Core uses the summon allowance and neither
        // Power Bond, Veiler nor Ash can partner Luminous for its Fusion.
        Start(8, Id.Core, Id.Dragon, Id.Realm, Id.Night, Id.Wurm, Id.Bond, Id.EffectVeiler, Id.Bond, Id.AshBlossomJoyousSpring);
        LeaveHand(Id.Dragon, CardLocation.Grave);
        ClientCard realm = LeaveHand(Id.Realm, CardLocation.Grave);
        ClientCard night = LeaveHand(Id.Night, CardLocation.Grave);
        ClientCard wurm = fromHand ? bot.Hand.Single(c => c.Id == Id.Wurm) : LeaveHand(Id.Wurm, CardLocation.Grave);
        duel.AddCard(CardLocation.MonsterZone, 20366274, 1, 1, (int)CardPosition.FaceUpAttack); // El Shaddoll Construct
        duel.AddCard(CardLocation.MonsterZone, 94977269, 1, 2, (int)CardPosition.FaceUpAttack); // El Shaddoll Winda
        ClientCard construct = duel.Fields[1].MonsterZone[1];
        ClientCard winda = duel.Fields[1].MonsterZone[2];
        UpdateStats(construct);
        UpdateStats(winda);
        if (macro)
            duel.AddCard(CardLocation.SpellZone, 30241314, 1, 0, (int)CardPosition.FaceUpAttack); // Macro Cosmos
        ClientCard luminous = ResolveCore(Id.Luminous, "Recover Luminous against Construct and Winda without a Fusion partner",
            Id.Herz, Id.Nachster, Id.Luminous, Id.Dragon, Id.Core);
        int disable = Id.Luminous * 16;
        Check(ai.OnSelectEffectYn(luminous, disable), "Use Luminous's disable trigger without a Fusion partner");
        BeginLink(luminous, disable);
        var offers = fromHand ? new[] { winda, construct } : new[] { construct, winda };
        ClientCard chosen = ai.OnSelectCard(offers, 1, 1, HintMsg.Disable, false).Single();
        Check(chosen == (macro ? construct : winda) && !ai.HaveSelectedCards(),
            macro ? "Keep Construct priority when Macro Cosmos prevents Wurm's graveyard payment"
                : "Disable Winda for a live Wurm in " + wurm.Location);
        duel.SolvingChainIndex = 1;
        Disable(chosen);
        ai.OnChainSolved(1);
        FinishChain();
        if (macro) return;

        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        foreach (ClientCard card in new[] { night, wurm })
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableDescs.Add(card == wurm ? Id.Wurm * 16 + 1 : 0);
            menu.ActivableCards.Add(card);
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.Activate && menu.ActivableCards[move.Index] == wurm,
            "Activate Wurm before spending a discard on Clockwork Night");
        ClientCard herz = Make(Id.Herz, CardLocation.Deck);
        Check(ai.OnSelectCard(new[] { Make(Id.Dragon, CardLocation.Deck), herz, Make(Id.Nachster, CardLocation.Deck) },
            1, 1, HintMsg.ToGrave, false).Single() == herz && !ai.HaveSelectedCards(), "Pay for Wurm with the offered deck Herz");
        duel.AddCard(CardLocation.Grave, herz, 0, -1, herz.Position, herz.RawId);
        ai.OnMove(herz, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Grave);
        BeginLink(wurm, Id.Wurm * 16 + 1);
        duel.SolvingChainIndex = 1;
        CardLocation source = wurm.Location;
        duel.RemoveCard(source, wurm, 0, wurm.Sequence);
        duel.AddCard(CardLocation.MonsterZone, wurm, 0, 1, wurm.Position, wurm.RawId);
        ai.OnMove(wurm, 0, (int)source, 0, (int)CardLocation.MonsterZone);
        Check(ai.OnSelectYesNo(Id.Wurm * 16 + 2)
            && ai.OnSelectCard(new[] { realm }, 1, 1, HintMsg.AddToHand, false).Single() == realm
            && !ai.HaveSelectedCards(), "Recover Realm after Wurm summons alongside Luminous");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private enum DragonChoice
    {
        Recovery, Reversed, NoWurm, NoCore, Disabled, NoLuminous, SpentDisable, NoFusion
    }

    private static void CoreBeforeDragon(DragonChoice test)
    {
        // Turn eight, end-two 03. The second Dragon is still in hand. Its
        // inherent summon would both consume Winda's allowance and shut off Core.
        var cards = new[] { Id.Dragon, Id.Core, Id.Realm, Id.Night, Id.Chimera, Id.Wurm,
            Id.Bond, Id.Bond, Id.EffectVeiler, Id.Dragon }.ToList();
        if (test == DragonChoice.NoLuminous) cards.AddRange(new[] { Id.Luminous, Id.Luminous });
        if (test == DragonChoice.SpentDisable) cards.Add(Id.Luminous);
        Start(8, cards.ToArray());
        bot.LifePoints = 2000;
        LeaveHand(Id.Dragon, CardLocation.Grave);
        ClientCard core = LeaveHand(Id.Core, test == DragonChoice.NoCore ? CardLocation.Removed : CardLocation.Grave);
        LeaveHand(Id.Realm, CardLocation.Grave);
        ClientCard night = LeaveHand(Id.Night, CardLocation.Grave);
        LeaveHand(Id.Chimera, CardLocation.Grave);
        ClientCard wurm = LeaveHand(Id.Wurm, test == DragonChoice.NoWurm ? CardLocation.Removed : CardLocation.Grave);
        ClientCard dragon = bot.Hand.Single(c => c.Id == Id.Dragon);
        if (test == DragonChoice.NoLuminous)
        {
            LeaveHand(Id.Luminous, CardLocation.Removed);
            LeaveHand(Id.Luminous, CardLocation.Removed);
        }
        if (test == DragonChoice.SpentDisable)
        {
            ClientCard earlier = LeaveHand(Id.Luminous, CardLocation.MonsterZone);
            BeginLink(earlier, Id.Luminous * 16);
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            FinishChain();
            duel.RemoveCard(CardLocation.MonsterZone, earlier, 0, earlier.Sequence);
            duel.AddCard(CardLocation.Grave, earlier, 0, -1, earlier.Position, earlier.RawId);
            ai.OnMove(earlier, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
        }
        if (test == DragonChoice.NoFusion)
            foreach (ClientCard card in bot.ExtraDeck.Where(c => c.IsCode(Id.Dawn, Id.Rampage)).ToArray())
                bot.ExtraDeck.Remove(card);
        duel.AddCard(CardLocation.MonsterZone, 20366274, 1, 1, (int)CardPosition.FaceUpAttack);
        duel.AddCard(CardLocation.MonsterZone, 94977269, 1, 2, (int)CardPosition.FaceUpAttack);
        ClientCard construct = duel.Fields[1].MonsterZone[1];
        ClientCard winda = duel.Fields[1].MonsterZone[2];
        UpdateStats(construct);
        UpdateStats(winda);
        if (test == DragonChoice.Disabled) Disable(winda);
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.SpecialSummonableCards.Add(dragon);
        var activations = test == DragonChoice.Reversed ? new[] { wurm, night, core } : new[] { core, night, wurm };
        foreach (ClientCard card in activations.Where(c => c.Location == CardLocation.Grave))
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableDescs.Add(card == night ? 0 : card.Id * 16 + 1);
            menu.ActivableCards.Add(card);
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        if (test != DragonChoice.Recovery && test != DragonChoice.Reversed && test != DragonChoice.NoWurm)
        {
            Check(move.Action == Action.SpSummon && menu.SpecialSummonableCards[move.Index] == dragon
                && !ai.HaveSelectedCards(), "Keep Dragon's self-summon with " + test);
            if (test == DragonChoice.SpentDisable)
            {
                duel.Turn += 2;
                ai.OnNewTurn();
                ai.OnNewPhase();
                move = ai.OnSelectIdleCmd(menu);
                Check(move.Action == Action.Activate && menu.ActivableCards[move.Index] == core,
                    "Restore the Core route when the second Luminous can disable Winda next turn");
            }
            return;
        }
        Check(move.Action == Action.Activate && menu.ActivableCards[move.Index] == core && !ai.HaveSelectedCards(),
            "Activate graveyard Core before Dragon's self-summon with " + test);
        ClientCard luminous = ResolvePaidCore(BanishCore(core), Id.Luminous, "Use Core's summon for Luminous and retain Dragon",
            Id.Nachster, Id.Herz, Id.Core, Id.Luminous);
        int disable = Id.Luminous * 16;
        Check(ai.OnSelectEffectYn(luminous, disable), "Use Luminous's trigger while Dragon is still in hand");
        BeginLink(luminous, disable);
        Check(ai.OnSelectCard(new[] { construct, winda }, 1, 1, HintMsg.Disable, false).Single() == winda
            && bot.Hand.Contains(dragon) && !ai.HaveSelectedCards(), "Lift Winda's limit and keep the Dragon partner");
        duel.SolvingChainIndex = 1;
        Disable(winda);
        ai.OnChainSolved(1);
        FinishChain();
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        foreach (ClientCard card in new[] { luminous, bot.Hand.First(c => c.Id == Id.Bond), wurm }
            .Where(c => c.Location != CardLocation.Removed))
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableCards.Add(card);
            menu.ActivableDescs.Add(card.Id == Id.Bond ? 0 : card.Id * 16 + 1);
        }
        move = ai.OnSelectIdleCmd(menu);
        if (test != DragonChoice.NoWurm)
        {
            Check(move.Action == Action.Activate && menu.ActivableCards[move.Index] == wurm,
                "After disabling Winda extend with Wurm before committing to a Fusion");
            return;
        }
        Check(move.Action == Action.Activate && menu.ActivableCards[move.Index] == luminous,
            "Fuse with the saved Dragon without risking Power Bond at 2000 LP");
        BeginLink(luminous, Id.Luminous * 16 + 1);
        duel.SolvingChainIndex = 1;
        ClientCard dawn = bot.ExtraDeck.Single(c => c.Id == Id.Dawn);
        ClientCard rampage = bot.ExtraDeck.First(c => c.Id == Id.Rampage);
        Check(ai.OnSelectCard(new[] { rampage, dawn }, 1, 1, HintMsg.SpSummon, false).Single() == dawn
            && ai.OnSelectCard(new[] { luminous }, 1, 1, HintMsg.FusionMaterial, false).Single() == luminous
            && ai.OnSelectCard(new[] { dragon }, 1, 1, HintMsg.FusionMaterial, false).Single() == dragon,
            "Make Dawn with Luminous and the offered hand Dragon after disabling Winda");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private enum LinkuribohBattle
    {
        Tribute, Reversed, MissingTarget, Disabled, DisabledLittle, NoLittle, NoRampage, Lethal
    }

    private static void LittleBeforeRampage(LinkuribohBattle test)
    {
        // end-lock 05, prompts 108-111. A Linkuriboh tribute zeros the
        // declared attacker for the whole turn, including subsequent attacks.
        Start(2);
        duel.Phase = DuelPhase.BattleStart;
        ai.OnNewPhase();
        ClientField enemy = duel.Fields[1];
        ClientCard rampage = Body(Id.Rampage, 2);
        UpdateStats(rampage, 4200);
        ClientCard little = Body(Id.Little, 6);
        duel.AddCard(CardLocation.MonsterZone, 41685633, 1, 1, (int)CardPosition.FaceUpAttack);
        duel.AddCard(CardLocation.MonsterZone, 15291624, 1, 2, (int)CardPosition.FaceUpAttack);
        duel.AddCard(CardLocation.MonsterZone, 41999284, 1, 6, (int)CardPosition.FaceUpAttack);
        ClientCard titan = enemy.MonsterZone[1];
        ClientCard colossus = enemy.MonsterZone[2];
        ClientCard link = enemy.MonsterZone[6];
        UpdateStats(titan);
        UpdateStats(colossus, 3100);
        Disable(colossus);
        UpdateStats(link);
        if (test == LinkuribohBattle.Disabled) Disable(link);
        if (test == LinkuribohBattle.DisabledLittle) Disable(little);
        if (test == LinkuribohBattle.Lethal) enemy.LifePoints = 3800;

        BattlePhase battle = duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        ClientCard first = test == LinkuribohBattle.NoRampage ? Body(Id.Dragon, 0) : rampage;
        ClientCard second = test == LinkuribohBattle.NoLittle ? Body(Id.Dragon, 0) : little;
        bool reverse = test == LinkuribohBattle.Reversed;
        foreach (ClientCard card in reverse ? new[] { second, first } : new[] { first, second })
        {
            card.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = battle.AttackableCards.Count;
            battle.AttackableCards.Add(card);
        }
        bool leadLittle = reverse || test == LinkuribohBattle.Tribute || test == LinkuribohBattle.MissingTarget;
        BattlePhaseAction attack = ai.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack
            && battle.AttackableCards[attack.Index] == (leadLittle ? little : first),
            "Choose the offered " + (leadLittle ? "S:P" : first.Name) + " attacker with " + test);
        if (test == LinkuribohBattle.MissingTarget)
        {
            Check(ai.OnSelectCard(new[] { titan, colossus }, 1, 1, HintMsg.AttackTarget, true).Count == 0,
                "Cancel S:P's attack when only the stronger defenders are legal");
            attack = ai.OnSelectBattleCmd(battle);
            Check(attack.Action == BattlePhaseAction.BattleAction.Attack && battle.AttackableCards[attack.Index] == rampage,
                "Use Rampage instead of repeating the canceled S:P attack");
            return;
        }
        var offers = reverse ? new[] { link, colossus, titan } : new[] { titan, colossus, link };
        ClientCard target = ai.OnSelectCard(offers, 1, 1, HintMsg.AttackTarget, true).Single();
        if (!leadLittle)
        {
            Check(offers.Contains(target) && (test != LinkuribohBattle.Lethal || target == link),
                "Keep legal battle targets and the available 3900 damage line with " + test);
            return;
        }
        Check(target == link && !ai.HaveSelectedCards(), "Attack the offered 300 ATK Linkuriboh with S:P");
        if (reverse) return;

        bot.BattlingMonster = little;
        enemy.BattlingMonster = link;
        ai.OnAttack();
        BeginLink(link);
        duel.RemoveCard(CardLocation.MonsterZone, link, 1, link.Sequence);
        duel.AddCard(CardLocation.Grave, link, 1, -1, link.Position, link.RawId);
        ai.OnMove(link, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
        int dodge = Id.Little * 16 + 1;
        Check(ai.OnSelectChain(new[] { little }, new[] { dodge }, new[] { false }, 0) == 0,
            "Chain S:P after Linkuriboh tributes itself");
        BeginLink(little, dodge);
        Check(ai.OnSelectCard(new[] { rampage, little }, 1, 1, HintMsg.Remove, false).Single() == little
            && ai.OnSelectCard(new[] { rampage, titan, colossus }, 1, 1, HintMsg.Remove, false).Single() == titan
            && !ai.HaveSelectedCards(), "Temporarily banish S:P and Titan, preserving Rampage");
        duel.SolvingChainIndex = 2;
        foreach (ClientCard card in new[] { little, titan })
        {
            duel.RemoveCard(CardLocation.MonsterZone, card, card.Controller, card.Sequence);
            duel.AddCard(CardLocation.Removed, card, card.Controller, 0, card.Position, card.RawId);
            ai.OnMove(card, card.Controller, (int)CardLocation.MonsterZone, card.Controller, (int)CardLocation.Removed);
        }
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        bot.BattlingMonster = enemy.BattlingMonster = null;
        battle.AttackableCards.Remove(little);
        attack = ai.OnSelectBattleCmd(battle);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && battle.AttackableCards[attack.Index] == rampage
            && ai.OnSelectCard(new[] { colossus }, 1, 1, HintMsg.AttackTarget, true).Single() == colossus,
            "Continue with the offered 4200 ATK Rampage against disabled Colossus");
    }

    private enum WindaTrap
    {
        Center, Left, Disabled, Ash, FullBackRow, NoRampage
    }

    private static void ImpermanenceAfterChimera(WindaTrap test)
    {
        // before-two 02, turn six. Knight took Winda's summon, Chimera
        // discarded Night and only column 4 is free for a hand spell.
        var cards = new[] { Id.Dragon, Id.Core, Id.Realm, Id.Night, Id.Chimera, Id.Bond, Id.EffectVeiler,
            Id.Cyberload, Id.InfiniteImpermanence, Id.InfiniteImpermanence, Id.CalledByTheGrave }.ToList();
        if (test == WindaTrap.FullBackRow) cards.Add(Id.HarpiesFeatherDuster);
        Start(6, cards.ToArray());
        bot.LifePoints = 5700;
        LeaveHand(Id.Dragon, CardLocation.Grave);
        LeaveHand(Id.Core, CardLocation.Grave);
        LeaveHand(Id.Realm, CardLocation.Grave);
        ClientCard chimera = LeaveHand(Id.Chimera, CardLocation.MonsterZone, 1);
        bot.ExtraDeck.Remove(bot.ExtraDeck.Single(c => c.Id == Id.Knight));
        ClientCard knight = Body(Id.Knight, 6);
        int slot = 0;
        foreach (int id in new[] { Id.Cyberload, Id.InfiniteImpermanence, Id.InfiniteImpermanence, Id.CalledByTheGrave })
            LeaveHand(id, CardLocation.SpellZone, slot++).Position = (int)CardPosition.FaceDownDefence;
        if (test == WindaTrap.FullBackRow)
            LeaveHand(Id.HarpiesFeatherDuster, CardLocation.SpellZone, 4).Position = (int)CardPosition.FaceDownDefence;
        if (test == WindaTrap.NoRampage)
            foreach (ClientCard card in bot.ExtraDeck.Where(c => c.Id == Id.Rampage).ToArray())
                bot.ExtraDeck.Remove(card);
        duel.AddCard(CardLocation.MonsterZone, 94977269, 1, 2, (int)CardPosition.FaceUpAttack);
        ClientCard winda = duel.Fields[1].MonsterZone[2];
        UpdateStats(winda);
        if (test == WindaTrap.Disabled)
        {
            Disable(winda);
            // A second effect monster keeps the set trap legally activatable.
            duel.AddCard(CardLocation.MonsterZone, 20366274, 1, 1, (int)CardPosition.FaceUpAttack);
            UpdateStats(duel.Fields[1].MonsterZone[1]);
        }
        ClientCard night = LeaveHand(Id.Night, CardLocation.Grave);
        if (test == WindaTrap.Ash)
            NegateWithAsh(chimera, Id.Chimera * 16);
        else
        {
            BeginLink(chimera, Id.Chimera * 16);
            duel.SolvingChainIndex = 1;
            duel.AddCard(CardLocation.Hand, Id.Bond, 0, -1, (int)CardPosition.FaceUpAttack);
            ai.OnMove(bot.Hand.Last(), 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
            ai.OnChainSolved(1);
            FinishChain();
        }

        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        int column = test == WindaTrap.Left ? 1 : 2;
        ClientCard trap = bot.SpellZone[column];
        foreach (ClientCard card in new[] { trap, bot.SpellZone[3 - column], bot.SpellZone[3], night })
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableDescs.Add(0);
            menu.ActivableCards.Add(card);
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        if (test != WindaTrap.Center && test != WindaTrap.Left)
        {
            Check((move.Action != Action.Activate || menu.ActivableCards[move.Index].Id != Id.InfiniteImpermanence)
                && !ai.HaveSelectedCards(), "Preserve set Impermanence with " + test);
            return;
        }
        Check(move.Action == Action.Activate && menu.ActivableCards[move.Index] == trap,
            "Activate the offered set Impermanence in column " + column + " before leaving Main Phase 1");
        trap.Position = (int)CardPosition.FaceUpAttack;
        BeginLink(trap);
        Check(ai.OnSelectCard(new[] { winda }, 1, 1, HintMsg.Disable, false).Single() == winda
            && !ai.HaveSelectedCards(), "Target Winda once to reopen the Link and Fusion summons");
        duel.SolvingChainIndex = 1;
        Disable(winda);
        ai.OnHintZone(0, 0x100 << column);
        ai.OnChainSolved(1);
        duel.RemoveCard(CardLocation.SpellZone, trap, 0, column);
        duel.AddCard(CardLocation.Grave, trap, 0, -1, trap.Position, trap.RawId);
        ai.OnMove(trap, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        FinishChain();

        ClientCard little = bot.ExtraDeck.Single(c => c.Id == Id.Little);
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.SpecialSummonableCards.Add(little);
        OfferHandEffect(menu, Id.Bond);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.SpSummon, "Use S:P before Power Bond once Winda is disabled");
        var materials = ai.OnSelectCard(new[] { chimera, knight }, 2, 2, HintMsg.LinkMaterial, false);
        Check(materials.Count == 2 && materials.Contains(knight) && materials.Contains(chimera),
            "Link with both offered effect monsters");
        ai.CleanSelectMaterials();
        foreach (ClientCard card in materials)
        {
            duel.RemoveCard(CardLocation.MonsterZone, card, 0, card.Sequence);
            duel.AddCard(CardLocation.Grave, card, 0, -1, card.Position, card.RawId);
            ai.OnMove(card, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
        }
        bot.ExtraDeck.Remove(little);
        duel.AddCard(CardLocation.MonsterZone, little, 0, 6, little.Position, little.RawId);
        ai.OnMove(little, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferHandEffect(menu, Id.Bond);
        uint released = 0x100u << column;
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate
            && ai.OnSelectPlace(Id.Bond, 1, released | 0x1000u) == 0x1000u,
            "Place Power Bond in safe column 4 instead of the just-negated column " + column);
        duel.Turn += 2;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Check(ai.OnSelectPlace(Id.Bond, 1, released | 0x1000u) == released,
            "Restore the ordinary spell placement order next turn");
    }

    private enum HerzRecovery
    {
        SaveDragon, DeckDragon, AnotherTarget, MissingNova, WrongLevel, SkillDrain
    }

    private static void HerzBeforeNova(HerzRecovery test, int spare, bool reverse)
    {
        // end-no 01-06, turn eight. Wurm just sent Herz and recovered Realm.
        // Only the Ash hands have an original Cyber Dragon left in the deck.
        bool deckDragon = test == HerzRecovery.DeckDragon;
        Start(8, Id.Dragon, Id.Core, Id.Herz, Id.Wurm, Id.Luminous, Id.Night, Id.Bond, Id.Bond, Id.Realm,
            spare, deckDragon ? Id.AshBlossomJoyousSpring : Id.Dragon);
        bot.LifePoints = 2000;
        duel.MainPhase.CanBattlePhase = true;
        ClientCard dragon = LeaveHand(Id.Dragon, CardLocation.Grave);
        ClientCard core = LeaveHand(Id.Core, test == HerzRecovery.AnotherTarget ? CardLocation.Grave : CardLocation.Removed);
        ClientCard luminous = LeaveHand(Id.Luminous, CardLocation.MonsterZone, 2);
        ClientCard herz = LeaveHand(Id.Herz, CardLocation.Grave);
        ClientCard wurm = LeaveHand(Id.Wurm, CardLocation.Grave);
        BeginLink(wurm, Id.Wurm * 16 + 1);
        duel.SolvingChainIndex = 1;
        duel.RemoveCard(CardLocation.Grave, wurm, 0, wurm.Sequence);
        duel.AddCard(CardLocation.MonsterZone, wurm, 0, 1, wurm.Position, wurm.RawId);
        ai.OnMove(wurm, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
        ai.OnChainSolved(1);
        FinishChain();
        duel.AddCard(CardLocation.MonsterZone, 20366274, 1, 1, (int)CardPosition.FaceUpAttack);
        duel.AddCard(CardLocation.MonsterZone, 94977269, 1, 2, (int)CardPosition.FaceUpAttack);
        UpdateStats(duel.Fields[1].MonsterZone[1]);
        UpdateStats(duel.Fields[1].MonsterZone[2]);
        Disable(duel.Fields[1].MonsterZone[2]);
        ClientCard nova = bot.ExtraDeck.Single(c => c.Id == Id.Nova);
        if (test == HerzRecovery.MissingNova) bot.ExtraDeck.Remove(nova);
        if (test == HerzRecovery.WrongLevel) UpdateStats(luminous, null, 4);
        if (test == HerzRecovery.SkillDrain)
            duel.AddCard(CardLocation.SpellZone, 82732705, 1, 0, (int)CardPosition.FaceUpAttack);

        int recover = Id.Herz * 16 + 2;
        // The native optional trigger arrives with -1. Its chain link still
        // carries offset 2. Also exercise clients giving the explicit effect.
        bool accepted = ai.OnSelectEffectYn(herz, reverse ? recover : -1);
        Check(accepted == (test != HerzRecovery.SaveDragon) && !ai.HaveSelectedCards(),
            "Choose whether to use Herz before Nova with " + test + " and spare " + spare);
        if (accepted)
        {
            BeginLink(herz, recover);
            duel.SolvingChainIndex = 1;
            ClientCard wanted = deckDragon ? Make(Id.Dragon, CardLocation.Deck)
                : test == HerzRecovery.AnotherTarget ? core : dragon;
            var cards = wanted == dragon ? new[] { dragon }
                : deckDragon && !reverse ? new[] { wanted, dragon } : new[] { dragon, wanted };
            Check(ai.OnSelectCard(cards, 1, 1, HintMsg.AddToHand, false).Single() == wanted,
                "Recover the offered " + wanted.Name + " from " + wanted.Location + " with " + test);
            if (deckDragon)
            {
                duel.AddCard(CardLocation.Hand, wanted, 0, -1, wanted.Position, wanted.RawId);
                ai.OnMove(wanted, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
            }
            ai.OnChainSolved(1);
            FinishChain();
        }
        if (!deckDragon && test != HerzRecovery.SaveDragon) return;

        Check(bot.Graveyard.Contains(dragon) && bot.Hand.Count(c => c.Id == Id.Dragon) == 1,
            "Leave a Dragon in each zone before the Xyz summon");
        var menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        OfferHandEffect(menu, Id.Night);
        menu.SpecialSummonableCards.Add(nova);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Use Clockwork Night before Nova");
        BeginLink(LeaveHand(Id.Night, CardLocation.SpellZone, 3));
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.SpecialSummonableCards.Add(nova);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.SpSummon, "Use the offered Nova with two Level 5 Machines");
        var bodies = reverse ? new[] { luminous, wurm } : new[] { wurm, luminous };
        var pair = ai.OnSelectCard(bodies, 2, 2, HintMsg.XyzMaterial, true);
        Check(pair.Count == 2 && pair.Contains(luminous) && pair.Contains(wurm), "Overlay Luminous and Wurm for Nova");
        ai.CleanSelectMaterials();
        foreach (ClientCard body in bodies)
        {
            duel.RemoveCard(CardLocation.MonsterZone, body, 0, body.Sequence);
            nova.RawOverlays.Add(body.RawId);
        }
        bot.ExtraDeck.Remove(nova);
        duel.AddCard(CardLocation.MonsterZone, nova, 0, 2, nova.Position, nova.RawId);
        ai.OnMove(nova, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
        menu = duel.MainPhase = new MainPhase { CanEndPhase = true, CanBattlePhase = true };
        menu.SpecialSummonableCards.Add(bot.ExtraDeck.Single(c => c.Id == Id.Infinity));
        foreach (int effect in reverse ? new[] { 1, 0 } : new[] { 0, 1 })
        {
            menu.ActivableIndexes.Add(menu.ActivableCards.Count);
            menu.ActivableCards.Add(nova);
            menu.ActivableDescs.Add(Id.Nova * 16 + effect);
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        Check(move.Action == Action.Activate && menu.ActivableDescs[move.Index] == Id.Nova * 16,
            "Use Nova's revival before its ATK boost or Infinity");
        BeginLink(nova, Id.Nova * 16);
        var overlays = nova.RawOverlays.Select(id => Make(id, CardLocation.Overlay)).ToArray();
        ClientCard cost = ai.OnSelectCard(overlays, 1, 1, HintMsg.RemoveXyz, false).Single();
        Check(cost.Id == Id.Wurm && nova.RawOverlays.Remove(cost.RawId), "Detach the offered Wurm for Nova");
        duel.AddCard(CardLocation.Grave, wurm, 0, -1, wurm.Position, wurm.RawId);
        var targets = reverse ? new[] { dragon, herz, wurm } : new[] { wurm, herz, dragon };
        Check(ai.OnSelectCard(targets, 1, 1, HintMsg.SpSummon, false).Single() == dragon && !ai.HaveSelectedCards(),
            "Target the saved graveyard Dragon over Herz and the detached Wurm");
        duel.SolvingChainIndex = 1;
        duel.RemoveCard(CardLocation.Grave, dragon, 0, dragon.Sequence);
        duel.AddCard(CardLocation.MonsterZone, dragon, 0, 1, dragon.Position, dragon.RawId);
        ai.OnMove(dragon, 0, (int)CardLocation.Grave, 0, (int)CardLocation.MonsterZone);
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void HerzMain2(int blocker, bool disabled, bool recover)
    {
        Start(6, Id.Luminous, Id.Wurm, Id.Dragon, Id.Dragon, Id.Herz);
        duel.Phase = DuelPhase.Main2;
        ai.OnNewPhase();
        LeaveHand(Id.Luminous, CardLocation.MonsterZone, 3);
        LeaveHand(Id.Wurm, CardLocation.MonsterZone, 4);
        ClientCard dragon = LeaveHand(Id.Dragon, CardLocation.Grave);
        ClientCard herz = LeaveHand(Id.Herz, CardLocation.Grave);
        CardLocation zone = blocker == 82732705 ? CardLocation.SpellZone : CardLocation.MonsterZone;
        duel.AddCard(zone, blocker, 1, 1, (int)(blocker == 0 ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack));
        ClientCard card = duel.GetCard(1, zone, 1);
        if (blocker != 0) UpdateStats(card);
        if (disabled) Disable(card);
        Check(ai.OnSelectEffectYn(herz, -1) == recover && !ai.HaveSelectedCards(),
            (recover ? "Recover Dragon in Main Phase 2 against " : "Reserve Dragon for Nova in Main Phase 2 against ")
            + (disabled ? "disabled " : "") + (blocker == 0 ? "an unknown set monster" : card.Name));
        if (!recover) return;
        BeginLink(herz, Id.Herz * 16 + 2);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { dragon }, 1, 1, HintMsg.AddToHand, false).Single() == dragon,
            "Take the only offered Dragon while " + card.Name + " prevents the Nova line");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void HerzAfterNight(int blocker, bool disabled, bool material, bool recover,
        bool defense = false, bool summoned = false, bool equipped = false)
    {
        Start(6, Id.Luminous, Id.Wurm, Id.Dragon, Id.Dragon, Id.Herz, Id.Night);
        duel.Phase = DuelPhase.Main2;
        ai.OnNewPhase();
        ClientCard luminous = LeaveHand(Id.Luminous, CardLocation.MonsterZone, 3);
        ClientCard wurm = LeaveHand(Id.Wurm, CardLocation.MonsterZone, 4);
        if (summoned)
        {
            duel.LastSummonPlayer = 0;
            duel.LastSummonedCards.Add(wurm);
            ai.OnSpSummoned();
            duel.LastSummonedCards.Clear();
        }
        ClientCard dragon = LeaveHand(Id.Dragon, CardLocation.Grave);
        ClientCard night = LeaveHand(Id.Night, CardLocation.Grave);
        var backRow = new[] { 23516703, 76218313, 26586849, 5255013, 15462014, 48716527, 24348804 };
        CardLocation zone = backRow.Contains(blocker) ? CardLocation.SpellZone : CardLocation.MonsterZone;
        duel.AddCard(zone, blocker, 1, 1, (int)(defense ? CardPosition.FaceUpDefence : CardPosition.FaceUpAttack));
        ClientCard enemy = duel.GetCard(1, zone, 1);
        if (defense) luminous.Position = wurm.Position = (int)CardPosition.FaceUpDefence;
        UpdateStats(enemy);
        if (material) enemy.RawOverlays.Add(79785958); // Evilswarm Castor
        if (blocker == 76218313)
        {
            duel.AddCard(CardLocation.MonsterZone, 78193831, 1, 2, (int)CardPosition.FaceUpAttack); // Buster Blader
            ClientCard wielder = duel.Fields[1].MonsterZone[2];
            UpdateStats(wielder);
            if (equipped) enemy.SetEquipTarget(wielder);
        }
        if (disabled) Disable(enemy);

        // Night banishes itself and discards Herz before searching for an EARTH Machine.
        duel.RemoveCard(CardLocation.Grave, night, 0, night.Sequence);
        duel.AddCard(CardLocation.Removed, night, 0, 0, night.Position, night.RawId);
        ai.OnMove(night, 0, (int)CardLocation.Grave, 0, (int)CardLocation.Removed);
        ClientCard herz = LeaveHand(Id.Herz, CardLocation.Grave);
        BeginLink(night);
        duel.SolvingChainIndex = 1;
        var offers = deck.Cards.Where(c => c.HasType(CardType.Monster) && c.Attribute == (int)CardAttribute.Earth
            && c.Race == (int)CardRace.Machine).Select(c => Make(c.Id, CardLocation.Deck)).ToArray();
        ClientCard reward = ai.OnSelectCard(offers, 1, 1, HintMsg.AddToHand, false).Single();
        duel.AddCard(CardLocation.Hand, reward, 0, -1, reward.Position, reward.RawId);
        ai.OnMove(reward, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        ai.OnChainSolved(1);
        FinishChain();
        Check(ai.OnSelectEffectYn(herz, -1) == recover && !ai.HaveSelectedCards(),
            (recover ? "Recover Dragon" : "Reserve Dragon") + " after Night against "
            + (disabled ? "disabled " : "") + enemy.Name + (material ? " with material" : "")
            + (defense ? " in defense" : "") + (summoned ? " after one summon" : "") + (equipped ? " equipped" : ""));
        if (!recover) return;
        BeginLink(herz, Id.Herz * 16 + 2);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { dragon }, 1, 1, HintMsg.AddToHand, false).Single() == dragon,
            "Retrieve the sole Dragon when " + enemy.Name + " prevents Nova's revival");
        ai.OnChainSolved(1);
        FinishChain();
    }

    private enum AvariceReply
    {
        Native, Reversed, Ash, NoCalled, MovedTarget, IronWall, NegatedColumn, MissingTargets
    }

    private static void CalledBeforeInfinity(AvariceReply test)
    {
        // end-no 02, turn nine. Pot needs all five targeted monsters to
        // remain in the graveyard. Save Infinity for the next activation.
        Start(9, Id.CalledByTheGrave, Id.Cyberload, Id.Core, Id.Dragon,
            test == AvariceReply.Ash ? Id.AshBlossomJoyousSpring : Id.Dragon);
        duel.Player = 1;
        bot.LifePoints = 2000;
        ClientField enemy = duel.Fields[1];
        LeaveHand(Id.Core, CardLocation.Removed);
        LeaveHand(Id.Dragon, CardLocation.MonsterZone, 1);
        ClientCard infinity = Body(Id.Infinity, 2);
        infinity.RawOverlays.AddRange(new[] { Id.Nova, 20366274 });
        ClientCard called = LeaveHand(Id.CalledByTheGrave, CardLocation.SpellZone, 2);
        ClientCard cyberload = LeaveHand(Id.Cyberload, CardLocation.SpellZone, 1);
        called.Position = cyberload.Position = (int)CardPosition.FaceDownDefence;
        if (test == AvariceReply.NegatedColumn)
        {
            ClientCard impermanence = Make(Id.InfiniteImpermanence, CardLocation.SpellZone);
            impermanence.Controller = 1;
            impermanence.Sequence = 2;
            BeginLink(impermanence);
            duel.SolvingChainIndex = 1;
            ai.OnHintZone(1, 0x400);
            ai.OnChainSolved(1);
            FinishChain();
        }
        if (test == AvariceReply.IronWall)
            duel.AddCard(CardLocation.SpellZone, 30459350, 1, 0, (int)CardPosition.FaceUpAttack);
        // Two separate Beast targets and an untargeted copy of Winda.
        foreach (int id in new[] { 3717252, 3717252, 95503687, 30328508, 94977269, 94977269 })
        {
            duel.AddCard(CardLocation.Grave, id, 1, -1, (int)CardPosition.FaceUpAttack);
            UpdateStats(enemy.Graveyard.Last());
        }
        var grave = enemy.Graveyard.ToArray();
        ClientCard winda = grave[5];
        ClientCard other = grave[4];
        duel.AddCard(CardLocation.SpellZone, 67169062, 1, 1, (int)CardPosition.FaceUpAttack);
        ClientCard pot = enemy.SpellZone[1];
        BeginLink(pot);
        ChainInfo link = duel.CurrentChainInfo.Single();
        foreach (ClientCard target in new[] { winda, grave[3], grave[2], grave[1], grave[0] })
        {
            if (test != AvariceReply.MissingTargets) link.Targets.Add(target);
            duel.ChainTargets.Add(target);
            duel.LastChainTargets.Add(target);
        }
        if (test == AvariceReply.MovedTarget)
        {
            duel.RemoveCard(CardLocation.Grave, winda, 1, winda.Sequence);
            duel.AddCard(CardLocation.Removed, winda, 1, 0, winda.Position, winda.RawId);
        }
        var offers = new[] { infinity, called, cyberload }.ToList();
        if (test == AvariceReply.NoCalled) offers.Remove(called);
        if (test == AvariceReply.Ash) offers.Add(bot.Hand.Single());
        bool reverse = test == AvariceReply.Reversed;
        if (reverse) offers.Reverse();
        int choice = ai.OnSelectChain(offers, new int[offers.Count], new bool[offers.Count], 0);
        bool useCalled = test == AvariceReply.Native || reverse;
        ClientCard expected = useCalled ? called : test == AvariceReply.Ash ? bot.Hand.Single() : infinity;
        Check(choice >= 0 && offers[choice] == expected && !ai.HaveSelectedCards(),
            "Answer Pot of Avarice with " + expected.Name + " for " + test);
        if (!useCalled) return;

        called.Position = (int)CardPosition.FaceUpAttack;
        if (!reverse) BeginLink(called);
        var targets = reverse ? grave.Reverse().ToArray() : grave;
        ClientCard selected = ai.OnSelectCard(targets, 1, 1, HintMsg.Remove, false).Single();
        Check(selected == winda && selected != other && link.Targets.Contains(selected) && !ai.HaveSelectedCards(),
            "Remove the targeted Winda and leave the other copy in the graveyard");
        if (reverse) BeginLink(called);
        duel.SolvingChainIndex = 2;
        duel.RemoveCard(CardLocation.Grave, selected, 1, selected.Sequence);
        duel.AddCard(CardLocation.Removed, selected, 1, 0, selected.Position, selected.RawId);
        ai.OnMove(selected, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
        ai.OnChainSolved(2);
        Check(link.Targets.Count(c => enemy.Graveyard.Contains(c)) == 4 && infinity.OverlayCount == 2,
            "Leave Pot with four targets and both Infinity materials intact");
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
        duel.ChainTargets.Clear();
        duel.LastChainTargets.Clear();
        duel.RemoveCard(CardLocation.SpellZone, pot, 1, pot.Sequence);
        duel.RemoveCard(CardLocation.SpellZone, called, 0, called.Sequence);
        duel.AddCard(CardLocation.Grave, pot, 1, -1, pot.Position, pot.RawId);
        duel.AddCard(CardLocation.Grave, called, 0, -1, called.Position, called.RawId);
        duel.AddCard(CardLocation.SpellZone, 44394295, 1, 2, (int)CardPosition.FaceUpAttack); // Shaddoll Fusion
        BeginLink(enemy.SpellZone[2]);
        Check(ai.OnSelectChain(new[] { cyberload, infinity }, new[] { 0, 0 }, new[] { false, false }, 0) == 1
            && !ai.HaveSelectedCards(), "Use Infinity on the next Shaddoll Fusion without a stale banish target");
        BeginLink(infinity);
        var overlays = infinity.RawOverlays.Select(id => Make(id, CardLocation.Overlay)).ToArray();
        ClientCard cost = ai.OnSelectCard(overlays, 1, 1, HintMsg.RemoveXyz, false).Single();
        Check(overlays.Contains(cost) && infinity.RawOverlays.Remove(cost.RawId) && infinity.OverlayCount == 1,
            "Detach a single offered material for Infinity's response");
        FinishChain();
    }

    private static void BudgetChecks()
    {
        Start(1, Id.Future, Id.Core);
        Type type = ai.Executor.GetType();
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        var gate = (SemaphoreSlim)type.GetField("SearchSlots", flags).GetValue(null);
        int limit = (int)type.GetField("DeadlineMs", flags).GetRawConstantValue();
        int permits = gate.CurrentCount;
        int held = 0;
        try
        {
            while (gate.Wait(0)) held++;
            var watch = Stopwatch.StartNew();
            Action fallback = StarterOffer(Id.Future).Action;
            watch.Stop();
            Check(held > 0 && watch.ElapsedMilliseconds >= limit / 2 && watch.ElapsedMilliseconds < limit + 500
                && type.GetField("choice", flags).GetValue(ai.Executor) == null && fallback == Action.Activate,
                "Saturated search returns a tactical fallback within the queue budget (" + watch.ElapsedMilliseconds + " ms)");
            Check(gate.CurrentCount == 0, "A timed out waiter releases no foreign permit");
        }
        finally
        {
            if (held > 0) gate.Release(held);
        }
        Check(StarterOffer(Id.Future).Action == Action.Activate && gate.CurrentCount == permits
            && type.GetField("choice", flags).GetValue(ai.Executor) != null,
            "An admitted search returns its permit and a real plan");
        var original = Stopwatch.StartNew();
        var offers = type.GetField("observedOffers", flags).GetValue(ai.Executor);
        var position = type.GetMethod("Observe", flags).Invoke(ai.Executor, null);
        Thread.Sleep(limit + 15);
        object expired = type.GetMethod("Search", flags).Invoke(null,
            new object[] { position, offers, false, original, CancellationToken.None });
        Check(expired == null, "Later search phases honor the original elapsed budget");

        // Install a real but unconnected client before the executor subscribes.
        var connection = new YGOClient();
        typeof(GameClient).GetProperty("Connection").SetValue(ai.Game, connection, null);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        ai.OnNewTurn();
        Check(StarterOffer(Id.Future).Action == Action.Activate, "Plan before the connection retires");
        connection.Close();
        connection.Update();
        var cancellation = (CancellationTokenSource)type.GetField("disconnected", flags).GetValue(ai.Executor);
        Check(cancellation.IsCancellationRequested && ai.OnSelectIdleCmd(duel.MainPhase).Action == Action.ToEndPhase
            && !ai.HaveSelectedCards() && gate.CurrentCount == permits,
            "Disconnect cancels replay of the cached menu without leaking selections or permits");
        Start(1, Id.Future, Id.Core);
        Check(StarterOffer(Id.Future).Action == Action.Activate && gate.CurrentCount == permits,
            "A new duel plans independently of the disconnected one");
    }

    private static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        DecksManager.Init();
        deck = Deck.Load(args[1]);
        Check(DecksManager.HasDeck("CyberDragonFusion") && deck != null && deck.Cards.Count == 43
            && deck.ExtraCards.Count == 15, "CyberDragonFusion registration and 43/15 list");
        BondChecks();
        LittleKnightChecks();
        LinkChoice(false);
        LinkChoice(true);
        CostRecovery();
        MaterialPrompts();
        AdditionalNormal();
        ConvexChecks();
        InterruptedSearch();
        OpposingTurn();
        ContactChecks();
        ContactMaterials();
        DawnCost();
        BattleChecks();
        StarterChecks();
        FutureOrigin(false, false);
        FutureOrigin(true, false);
        FutureOrigin(false, true);
        FutureOrigin(true, true);
        RemovalChecks();
        PreserveCombatAfterLink();
        KnightAfterRevival();
        KnightAfterNegation();
        KnightLimits();
        RepairForCore(1);
        RepairForCore(3);
        RepairColumn(false);
        RepairColumn(true);
        CoreRecovery();
        CoreAfterNachster(false);
        CoreAfterNachster(true);
        RampageTargets(true);
        RampageTargets(false);
        RampageLimits();
        LuminousMaterials(0);
        LuminousMaterials(2);
        LuminousMaterials(3);
        LuminousBeforeNachster(false);
        LuminousBeforeNachster(true);
        NachsterRevival(Id.Dragon);
        NachsterRevival(Id.Luminous);
        NachsterRevival(Id.Herz);
        MirrorForceResponses(false);
        MirrorForceResponses(true);
        BattleBeforeDawn(false);
        BattleBeforeDawn(true);
        DawnTimingLimits();
        LuminousDisableLimits();
        BondRampageMaterials(false, 0);
        BondRampageMaterials(true, 0);
        BondRampageMaterials(false, 3);
        CoreUnderWinda(false, false);
        CoreUnderWinda(true, true);
        CoreUnderWinda(true, false);
        WindaBeforeFusion(false, true, true);
        WindaBeforeFusion(true, false, false);
        WindaBeforeFusion(true, true, false);
        WindaBeforeFusion(true, true, true);
        WindaBeforeWurm(false, true);
        WindaBeforeWurm(false, false);
        WindaBeforeWurm(true, false);
        foreach (DragonChoice test in Enum.GetValues(typeof(DragonChoice)))
            CoreBeforeDragon(test);
        foreach (LinkuribohBattle test in Enum.GetValues(typeof(LinkuribohBattle)))
            LittleBeforeRampage(test);
        foreach (WindaTrap test in Enum.GetValues(typeof(WindaTrap)))
            ImpermanenceAfterChimera(test);
        foreach (int spare in new[] { Id.HarpiesFeatherDuster, Id.Switchyard, Id.Disablaster })
        {
            HerzBeforeNova(HerzRecovery.SaveDragon, spare, spare == Id.Switchyard);
            HerzBeforeNova(HerzRecovery.DeckDragon, spare, spare == Id.Disablaster);
        }
        HerzBeforeNova(HerzRecovery.AnotherTarget, Id.HarpiesFeatherDuster, false);
        HerzBeforeNova(HerzRecovery.MissingNova, Id.HarpiesFeatherDuster, false);
        HerzBeforeNova(HerzRecovery.WrongLevel, Id.HarpiesFeatherDuster, false);
        HerzBeforeNova(HerzRecovery.SkillDrain, Id.HarpiesFeatherDuster, false);
        HerzMain2(42009836, false, true); // Fossil Dyna Pachycephalo
        HerzMain2(47084486, false, true); // Vanity's Fiend
        HerzMain2(59509952, false, true); // Archlord Kristya
        HerzMain2(72634965, false, true); // Vanity's Ruler
        HerzMain2(41855169, false, true); // Jowgen the Spiritualist
        HerzMain2(86099788, false, true); // The Last Warrior from Another Planet
        HerzMain2(12435193, false, true); // Koa'ki Meiru Drago
        // Nova and Cyber Dragon are both LIGHT, so Heavens permits both summons.
        HerzMain2(10963799, false, true); // Barrier Statue of the Torrent
        HerzMain2(19740112, false, true); // Barrier Statue of the Drought
        HerzMain2(47961808, false, true); // Barrier Statue of the Inferno
        HerzMain2(73356503, false, true); // Barrier Statue of the Stormwinds
        HerzMain2(84478195, false, true); // Barrier Statue of the Abyss
        HerzMain2(46145256, false, false); // Barrier Statue of the Heavens
        HerzMain2(94977269, false, true); // El Shaddoll Winda
        HerzMain2(94977269, true, false);
        HerzMain2(42009836, true, false);
        HerzMain2(72634965, true, false);
        HerzMain2(82732705, true, false); // Skill Drain
        HerzMain2(0, false, false);
        // Amorphage Sloth, Amorphage Goliath, Nekroz of Unicore, Evilswarm Ophion and Ally of Justice Quarantine.
        foreach (int blocker in new[] { 32687071, 69072185, 89463537, 91279700, 72845813 })
        {
            HerzAfterNight(blocker, false, blocker == 91279700, true);
            HerzAfterNight(blocker, true, blocker == 91279700, false);
        }
        HerzAfterNight(91279700, false, false, false);
        HerzAfterNight(46145256, false, false, false); // Barrier Statue of the Heavens
        HerzAfterNight(90590303, false, false, true, defense: true); // Number 41: Bagooska
        HerzAfterNight(90590303, false, false, false);
        HerzAfterNight(90590303, true, false, false, defense: true);
        // Summon Limit must leave room for both Nova and the revived Dragon.
        HerzAfterNight(23516703, false, false, true, summoned: true);
        HerzAfterNight(23516703, false, false, false);
        HerzAfterNight(23516703, true, false, false, summoned: true);
        HerzAfterNight(76218313, false, false, true, equipped: true); // Dragon Buster Destruction Sword
        HerzAfterNight(76218313, false, false, false);
        HerzAfterNight(76218313, true, false, false, equipped: true);
        // Royal Prison, Zefra Path, Hollow Giants, The Monarchs Erupt, Lose 1 Turn and Ursarctic Septentrion.
        foreach (int blocker in new[] { 26586849, 5255013, 15462014, 48716527, 24348804, 53087962 })
        {
            HerzAfterNight(blocker, false, false, true);
            HerzAfterNight(blocker, true, false, false);
        }
        foreach (AvariceReply test in Enum.GetValues(typeof(AvariceReply)))
            CalledBeforeInfinity(test);
        BudgetChecks();
        Console.WriteLine("Passed {0} CyberDragonFusion checks.", checks);
        return 0;
    }
}
