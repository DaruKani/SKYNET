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
using Id = WindBot.Game.AI.Decks.DoomZExecutor.CardId;
using Action = WindBot.Game.MainPhaseAction.MainAction;

// Synthetic legal offers. Run against the Standard CDB and AI_DoomZ.ydk.
internal static class DoomZChecks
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
    private static void UpdateStats(ClientCard card)
    {
        NamedCard data = card.Data;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        using (var reader = new BinaryReader(stream))
        {
            writer.Write((int)(Query.Type | Query.Level | Query.Rank | Query.Race | Query.Attribute
                | Query.Attack | Query.Defence | Query.BaseAttack | Query.BaseDefence | Query.Link));
            writer.Write(data.Type);
            writer.Write(data.HasType(CardType.Xyz) || data.HasType(CardType.Link) ? 0 : data.Level);
            writer.Write(data.HasType(CardType.Xyz) ? data.Level : 0);
            writer.Write(data.Attribute);
            writer.Write(data.Race);
            writer.Write(data.Attack);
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
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "DoomZ", Dialog = "default" }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        ai.OnNewTurn();
        ai.OnNewPhase();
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

    private static ClientCard LeaveHand(int id, CardLocation destination, int slot = 0)
    {
        ClientCard card = bot.Hand.First(c => c.Id == id);
        bot.Hand.Remove(card);
        duel.AddCard(destination, card, 0, slot, (int)CardPosition.FaceUpAttack, card.RawId);
        ai.OnMove(card, 0, (int)CardLocation.Hand, 0, (int)destination);
        return card;
    }

    private static void OfferHandEffect(MainPhase menu, int id, int desc = 0)
    {
        menu.ActivableIndexes.Add(menu.ActivableCards.Count);
        menu.ActivableCards.Add(bot.Hand.First(c => c.Id == id));
        menu.ActivableDescs.Add(desc);
    }

    private static ClientCard DeckCard(int id)
    {
        ClientCard card = Make(id, CardLocation.Deck);
        UpdateStats(card);
        return card;
    }

    private static ClientCard Opponent(int id, int slot, bool defense = false)
    {
        ClientCard card = Make(id, CardLocation.MonsterZone);
        UpdateStats(card);
        card.Controller = 1;
        card.Sequence = slot;
        card.Position = (int)(defense ? CardPosition.FaceUpDefence : CardPosition.FaceUpAttack);
        duel.Fields[1].MonsterZone[slot] = card;
        return card;
    }

    private static MainPhase Menu()
    {
        return duel.MainPhase = new MainPhase
        {
            CanEndPhase = true,
            CanBattlePhase = duel.Turn > 1 && duel.Phase == DuelPhase.Main1
        };
    }

    private static void OfferEffect(MainPhase menu, ClientCard source, int desc)
    {
        menu.ActivableIndexes.Add(menu.ActivableCards.Count);
        menu.ActivableCards.Add(source);
        menu.ActivableDescs.Add(desc);
    }

    private static void Normal(MainPhase menu, params int[] ids)
    {
        foreach (int id in ids)
        {
            ClientCard card = bot.Hand.First(c => c.Id == id && !menu.SummonableCards.Contains(c));
            card.ActionIndex[(int)Action.Summon] = menu.SummonableCards.Count;
            menu.SummonableCards.Add(card);
        }
    }

    private static ClientCard Spell(int id, int slot, bool enemy = false)
    {
        ClientCard card = Make(id, CardLocation.SpellZone);
        UpdateStats(card);
        card.Sequence = slot;
        card.Controller = enemy ? 1 : 0;
        duel.Fields[card.Controller].SpellZone[slot] = card;
        return card;
    }

    private static ClientCard Grave(int id)
    {
        ClientCard card = Make(id, CardLocation.Grave);
        UpdateStats(card);
        bot.Graveyard.Add(card);
        return card;
    }

    private static void Resolve()
    {
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        FinishChain();
    }

    private static void OpenCompetition()
    {
        Start(1, Id.Terminus, Id.Change, Id.Elara, Id.Amalthe, Id.AshBlossomJoyousSpring);
    }

    private static MainPhaseAction Compete()
    {
        var menu = Menu();
        Normal(menu, Id.Amalthe, Id.Elara);
        OfferHandEffect(menu, Id.Terminus, Id.Terminus * 16);
        OfferHandEffect(menu, Id.Change);
        return ai.OnSelectIdleCmd(menu);
    }

    private static void Interruption()
    {
        OpenCompetition();
        MainPhaseAction action = Compete();
        Check(action.Action == Action.Summon && action.Index == 1 && !ai.HaveSelectedCards(),
            "Choose normal Elara over Amalthe, Change and Terminus without queuing a selection");

        Start(1, Id.Change, Id.Terminus, Id.AshBlossomJoyousSpring);
        var menu = Menu();
        OfferHandEffect(menu, Id.Terminus, Id.Terminus * 16);
        OfferHandEffect(menu, Id.Change);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.Activate && action.Index == 1,
            "Lead with Change when no normal starter is available");
        ClientCard change = LeaveHand(Id.Change, CardLocation.SpellZone);
        BeginLink(change);
        duel.SolvingChainIndex = 1;
        var choices = new[] { DeckCard(Id.Patron), DeckCard(Id.Elara), DeckCard(Id.Amalthe) };
        Check(ai.OnSelectCard(choices, 1, 1, HintMsg.Destroy, false).Single() == choices[2],
            "A spare payment unlocks the Amalthe destruction route");
        Resolve();
        var amalthe = Grave(Id.Amalthe);
        Check(ai.OnSelectChain(new[] { amalthe }, new[] { Id.Amalthe * 16 }, new[] { false }) == 0,
            "Use the destroyed Amalthe search");
        NegateWithAsh(amalthe, Id.Amalthe * 16);
        duel.RemoveCard(CardLocation.SpellZone, change, 0, 0);
        duel.AddCard(CardLocation.Grave, change, 0, 0, (int)CardPosition.FaceUpAttack, change.Id);
        ai.OnMove(change, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        menu = Menu();
        OfferHandEffect(menu, Id.Terminus, Id.Terminus * 16);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.Activate && action.Index == 0 && !ai.HaveSelectedCards(),
            "Switch to the live Terminus offer after Ash stops Amalthe");
        BeginLink(LeaveHand(Id.Terminus, CardLocation.SpellZone), Id.Terminus * 16);
        duel.SolvingChainIndex = 1;
        var patron = DeckCard(Id.Patron);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Jupredo), patron }, 1, 1, HintMsg.ToGrave, false).Single() == patron,
            "Terminus opens by sending the offered Patron");
        Check(ai.OnSelectYesNo(Id.Terminus * 16 + 2), "Accept the optional DARK Fairy search");
        ClientCard medius = DeckCard(Id.Medius);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Vidolium), medius }, 1, 1, HintMsg.AddToHand, false).Single() == medius,
            "The available normal summon makes Medius a live starter");
        Resolve();
        duel.AddCard(CardLocation.Hand, medius, 0, bot.Hand.Count, medius.Position, medius.Id);
        ai.OnMove(medius, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
        menu = Menu();
        Normal(menu, Id.Medius);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Summon, "Use the recovered Medius normal");
    }

    private static void ResolveDroll()
    {
        var droll = Make(94145021, CardLocation.Grave);
        droll.Controller = 1;
        duel.Fields[1].Graveyard.Add(droll);
        BeginLink(droll);
        Resolve();
    }

    private static void UnderDroll()
    {
        OpenCompetition();
        ResolveDroll();
        MainPhaseAction action = Compete();
        Check(action.Action == Action.Summon && action.Index == 1, "Under Droll use Elara to set from Deck");
        ClientCard elara = LeaveHand(Id.Elara, CardLocation.MonsterZone);
        Check(ai.OnSelectEffectYn(elara, Id.Elara * 16), "Droll permits Elara's Set effect");
        BeginLink(elara, Id.Elara * 16);
        duel.SolvingChainIndex = 1;
        var equip = DeckCard(Id.Adrasteia);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Destruction), equip }, 1, 1, HintMsg.Set, false).Single() == equip,
            "Set Adrasteia from the actual offered cards");
        Resolve();
        Start(1, Id.Change, Id.AshBlossomJoyousSpring);
        ResolveDroll();
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Change);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Change still enables a direct Set after Droll");
        BeginLink(LeaveHand(Id.Change, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        var target = DeckCard(Id.Elara);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Amalthe), DeckCard(Id.Patron), target },
            1, 1, HintMsg.Destroy, false).Single() == target,
            "Destroy Elara to set from Deck while Droll blocks searches");
        Resolve();
    }

    private static void CompactRoutes()
    {
        Start(1, Id.Change);
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Change);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Open a one-card Change line without a Vidolia cost");
        BeginLink(LeaveHand(Id.Change, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        ClientCard patron = DeckCard(Id.Patron);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Amalthe), patron }, 1, 1, HintMsg.Destroy, false).Single() == patron,
            "A lone Change destroys Patron to find Elara");
        Resolve();
        BeginLink(Grave(Id.Patron), Id.Patron * 16 + 1);
        duel.SolvingChainIndex = 1;
        var elara = DeckCard(Id.Elara);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Amalthe), elara }, 1, 1, HintMsg.AddToHand, false).Single() == elara,
            "Patron finds the normal starter without a spare payment");
        Resolve();
        foreach (bool amalthe in new[] { false, true })
        {
            Start();
            ClientCard boss = Body(Id.Graflareio, 0);
            boss.RawOverlays.AddRange(amalthe
                ? new[] { Id.Drastea, Id.Drastrius, Id.Adrasteia }
                : new[] { Id.Elara, Id.Diactorus, Id.Adrasteia });
            if (amalthe) Grave(Id.Amalthe);
            BeginLink(boss, Id.Graflareio * 16 + 1);
            ClientCard[] offered = boss.Overlays.Select(id => Make(id, CardLocation.Overlay)).ToArray();
            Check(ai.OnSelectCard(offered, 1, 1, HintMsg.RemoveXyz, false).Single().Id == Id.Adrasteia,
                "Detach Adrasteia for the short " + (amalthe ? "Amalthe" : "Elara") + " line");
            boss.RawOverlays.Remove(Id.Adrasteia);
            Grave(Id.Adrasteia);
            duel.SolvingChainIndex = 1;
            var raiders = DeckCard(Id.Raiders);
            Check(ai.OnSelectCard(new[] { DeckCard(Id.Change), raiders }, 1, 1,
                HintMsg.AddToHand, false).Single() == raiders,
                "No spare card means Raiders from " + (amalthe ? "Amalthe" : "Elara"));
            duel.AddCard(CardLocation.Hand, raiders, 0, 0, raiders.Position, raiders.Id);
            Check(ai.OnSelectYesNo(Id.Graflareio * 16 + 3) == !amalthe,
                amalthe ? "Retain the rank five for Raiders" : "Break the rank five to recruit Patron");
            Resolve();
        }
    }

    private static void LifeBoundary(bool drastea, bool spare)
    {
        Start();
        ClientCard body = Body(drastea ? Id.Drastea : Id.Graflareio, 0);
        if (drastea)
        {
            Spell(Id.Doomdurg, 0).SetEquipTarget(body);
            Spell(Id.Jupredo, 1).SetEquipTarget(body);
        }
        else
        {
            body.RawOverlays.Add(Id.Drastrius);
            Grave(Id.Amalthe);
        }
        var command = Grave(Id.Adrasteia);
        bot.LifePoints = (drastea ? 800 : 500) + (spare ? 1 : 0);
        MainPhase menu = Menu();
        OfferEffect(menu, command, Id.Adrasteia * 16 + 1);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        Check((action.Action == Action.Activate) == spare,
            "Adrasteia at " + bot.LifePoints + " LP against " + (drastea ? "level eight" : "rank five"));
        if (!spare) return;
        BeginLink(command, Id.Adrasteia * 16 + 1);
        Check(ai.OnSelectCard(new[] { body }, 1, 1, HintMsg.Equip, false).Single() == body,
            "Equip the offered body while retaining the last LP");
    }

    private static void NegateAndDetach(int state)
    {
        Start(2);
        duel.Player = 1;
        ClientCard boss = Body(Id.Varudras, 0);
        boss.RawOverlays.AddRange(new[] { Id.Jupredo, Id.Jupredo });
        ClientCard friend = Body(Id.Regulus, 1);
        ClientCard other = state == 0 ? Make(Id.AshBlossomJoyousSpring, CardLocation.Grave)
            : Spell(Id.Change, 0, true);
        other.Controller = 1;
        if (state == 0) duel.Fields[1].Graveyard.Add(other);
        var monster = state >= 2 ? Opponent(Id.Medius, 0) : null;
        var valley = state == 3 ? Spell(47355498, 5, true) : null;
        BeginLink(other);
        Check(ai.OnSelectChain(new[] { boss }, new[] { Id.Varudras * 16 + 1 }, new[] { false }) == 0,
            "Offer Varudras as a response to an opposing activation");
        BeginLink(boss, Id.Varudras * 16 + 1);
        ClientCard[] offered = boss.Overlays.Select(id => Make(id, CardLocation.Overlay)).ToArray();
        ClientCard first = ai.OnSelectCard(offered, 1, 1, HintMsg.RemoveXyz, false).Single();
        Check(offered.Contains(first), "Pay exactly one Varudras material for the negate");
        boss.RawOverlays.RemoveAt(0);
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        bool pay = ai.OnSelectYesNo(Id.Varudras * 16 + 3);
        if (state < 2)
        {
            Check(!pay && !ai.HaveSelectedCards(), state == 0
                ? "No second payment against an empty opposing field"
                : "Avoid paying again to destroy a negated Quick-Play Spell that is leaving");
            return;
        }
        Check(pay, "Spend the second material only for a remaining opposing card");
        ClientCard remaining = offered.Single(c => c != first);
        Check(ai.OnSelectCard(new[] { remaining }, 1, 1, HintMsg.RemoveXyz, false).Single() == remaining,
            "Use the remaining physical material and never reuse the first");
        boss.RawOverlays.Clear();
        var board = new[] { boss, friend, other, monster, valley }.Where(c => c != null).ToList();
        // The extra destroy after a negate has no HINTMSG_DESTROY in c70636044.lua.
        ClientCard picked = ai.OnSelectCard(board, 1, 1, 0, false).Single();
        Check(picked.Controller == 1 && picked == (valley ?? monster), state == 3
            ? "Remove active Necrovalley over a beatable opposing body"
            : "Destroy the lasting opponent card without targeting our own bosses");
        ai.OnChainSolved(2);
        Resolve();
    }

    private static void VidoliaCost()
    {
        Start(1, Id.Destruction, Id.Drastea, Id.AshBlossomJoyousSpring);
        var field = Spell(Id.Vidolia, 5);
        var menu = Menu();
        OfferEffect(menu, field, Id.Vidolia * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Use Vidolia with a safe spare hand card");
        var reveals = bot.ExtraDeck.Where(c => c.Id == Id.Jupiter).ToArray();
        Check(reveals.Contains(ai.OnSelectCard(reveals, 1, 1, HintMsg.Confirm, false).Single()),
            "Reveal an offered Jupiter before Vidolia is chained");
        BeginLink(field, Id.Vidolia * 16 + 1);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(bot.Hand.ToList(), 1, 1, HintMsg.Remove, false).Single() == bot.Hand[2],
            "Banish the spare Ash face-down and preserve Drastea and Destruction");
        ClientCard recruit = DeckCard(Id.Jupredo);
        Check(ai.OnSelectCard(new[] { recruit }, 1, 1, HintMsg.OperateCard, false).Single() == recruit,
            "Vidolia recruits the offered monster mentioning the reveal");
        Check(ai.OnSelectOption(new[] { 1190, 1152 }) == 1 && ai.OnSelectOption(new[] { 1152, 1190 }) == 0,
            "Select the special summon option independently of prompt order");
        Resolve();

        Start(1, Id.Destruction);
        field = Spell(Id.Vidolia, 5);
        menu = Menu();
        OfferEffect(menu, field, Id.Vidolia * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action != Action.Activate && !ai.HaveSelectedCards(),
            "Preserve the sole interaction instead of paying it for a stranded Jupredo");
    }

    private static MainPhase RaidersMenu(ClientCard raiders)
    {
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Drastea, Id.Drastea * 16);
        OfferEffect(menu, raiders, Id.Raiders * 16);
        return menu;
    }

    private static void RaidersRecovery(bool negated)
    {
        Start(1, Id.Raiders, Id.Drastea, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence, Id.CalledByTheGrave);
        ClientCard raiders = LeaveHand(Id.Raiders, CardLocation.SpellZone);
        BeginLink(raiders);
        Resolve();
        MainPhaseAction move = ai.OnSelectIdleCmd(RaidersMenu(raiders));
        Check(move.Action == Action.Activate && move.Index == 1 && !ai.HaveSelectedCards(),
            "Use Raiders to recruit a starter before sacrificing it to Drastea");
        if (negated)
        {
            NegateWithAsh(raiders, Id.Raiders * 16);
            Check(bot.HasInHand(Id.Drastea) && !ai.HaveSelectedCards(),
                "Ash stops Raiders before its destruction at resolution");
            MainPhase menu = Menu();
            OfferHandEffect(menu, Id.Drastea, Id.Drastea * 16);
            MainPhaseAction response = ai.OnSelectIdleCmd(menu);
            Check(response.Action == Action.Activate && response.Index == 0,
                "After Ash the unused Drastea can still target Raiders");
            BeginLink(bot.Hand.Single(c => c.Id == Id.Drastea), Id.Drastea * 16);
            Check(ai.OnSelectCard(new[] { raiders }, 1, 1, HintMsg.Destroy, false).Single() == raiders,
                "Select the offered face-up Raiders at activation before Drastea resolves");
            return;
        }

        BeginLink(raiders, Id.Raiders * 16);
        duel.SolvingChainIndex = 1;
        ClientCard drastea = bot.Hand.Single(c => c.Id == Id.Drastea);
        Check(ai.OnSelectCard(new[] { drastea }, 1, 1, HintMsg.Destroy, false).Single() == drastea,
            "Destroy Drastea from hand during Raiders resolution");
        LeaveHand(Id.Drastea, CardLocation.Grave);
        var elara = DeckCard(Id.Elara);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Amalthe), elara, DeckCard(Id.Patron) },
            1, 1, HintMsg.OperateCard, false).Single() == elara,
            "With Drastea in the graveyard recruit Elara from the actual options");
        Check(ai.OnSelectOption(new[] { 1152, 1190 }) == 0, "Take the special summon over adding Elara");
        duel.AddCard(CardLocation.MonsterZone, elara, 0, 0, (int)CardPosition.FaceUpAttack, elara.Id);
        ai.OnMove(elara, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
        Resolve();
        Check(ai.OnSelectEffectYn(elara, Id.Elara * 16), "Use Elara after the Raiders summon");
        BeginLink(elara, Id.Elara * 16);
        duel.SolvingChainIndex = 1;
        var equip = DeckCard(Id.Adrasteia);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Doomdurg), DeckCard(Id.Destruction), equip },
            1, 1, HintMsg.Set, false).Single() == equip,
            "Elara sets the equip that can revive the destroyed Drastea");
        Resolve();

        // Graflareio detached the equip, found Change and floated into
        // Patron. The recovered equip destroys Patron before the selection.
        duel.RemoveCard(CardLocation.MonsterZone, elara, 0, 0);
        duel.AddCard(CardLocation.Grave, elara, 0, 0, (int)CardPosition.FaceUpAttack, elara.Id);
        Grave(Id.Graflareio);
        ClientCard change = DeckCard(Id.Change);
        duel.AddCard(CardLocation.Hand, change, 0, bot.Hand.Count, change.Position, change.Id);
        var patron = Body(Id.Patron, 0);
        var command = Spell(Id.Adrasteia, 1);
        command.SetEquipTarget(patron);
        BeginLink(command, Id.Adrasteia * 16);
        duel.SolvingChainIndex = 1;
        duel.RemoveCard(CardLocation.MonsterZone, patron, 0, 0);
        duel.AddCard(CardLocation.Grave, patron, 0, 0, (int)CardPosition.FaceUpAttack, patron.Id);
        Check(ai.OnSelectCard(new[] { elara, drastea }, 1, 1, HintMsg.SpSummon, false).Single() == drastea,
            "Return Drastea instead of the spent Elara after Raiders");
        duel.RemoveCard(CardLocation.Grave, drastea, 0, drastea.Sequence);
        duel.AddCard(CardLocation.MonsterZone, drastea, 0, 0, (int)CardPosition.FaceUpDefence, drastea.Id);
        Resolve();
        BeginLink(patron, Id.Patron * 16 + 1);
        duel.SolvingChainIndex = 1;
        var doomdurg = DeckCard(Id.Doomdurg);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Change), doomdurg }, 1, 1, HintMsg.AddToHand, false).Single() == doomdurg,
            "Get the missing Command over a duplicate Change for the recovered Drastea");
        Resolve();
    }

    private static void ResolveOpposingDrawEffect(int id)
    {
        var draw = Make(id, CardLocation.Grave);
        draw.Controller = 1;
        duel.Fields[1].Graveyard.Add(draw);
        BeginLink(draw);
        Resolve();
    }

    private static void VidoliaLink(int block)
    {
        Start(1, Id.Vidolia, Id.AshBlossomJoyousSpring, Id.InfiniteImpermanence, Id.CalledByTheGrave, Id.AshBlossomJoyousSpring);
        if (block == 1) ResolveDroll();
        if (block == 2) ResolveOpposingDrawEffect(23434538);
        if (block == 3) ResolveOpposingDrawEffect(42141493);
        if (block == 4) Opponent(15291624, 0);
        ClientCard field = LeaveHand(Id.Vidolia, CardLocation.SpellZone, 5);
        BeginLink(field, Id.Vidolia * 16);
        Resolve();
        BeginLink(field, Id.Vidolia * 16 + 1);
        duel.SolvingChainIndex = 1;
        var spent = LeaveHand(Id.AshBlossomJoyousSpring, CardLocation.Removed);
        spent.Position = (int)CardPosition.FaceDownDefence;
        ClientCard jupredo = Body(Id.Jupredo, 0);
        Resolve();
        var menu = Menu();
        OfferEffect(menu, jupredo, Id.Jupredo * 16 + 1);
        var knight = bot.ExtraDeck.Single(c => c.Id == Id.Knight);
        menu.SpecialSummonableCards.Add(knight);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        if (block != 0)
        {
            Check(action.Action == Action.ToEndPhase && !ai.HaveSelectedCards(),
                "Keep Jupredo when a search lock or a draw effect cuts off the Link route " + block);
            return;
        }
        Check(action.Action == Action.SpSummon && action.Index == 0,
            "Bridge through Clockwork Knight before spending the normal summon");
        Check(ai.OnSelectCard(new[] { jupredo }, 1, 1, HintMsg.LinkMaterial, false).Single() == jupredo,
            "Use the actual Jupredo as the Link material");
        // The special summon packet retires the material selector before the next trigger.
        ai.CleanSelectMaterials();
        duel.RemoveCard(CardLocation.MonsterZone, jupredo, 0, 0);
        duel.RemoveCard(CardLocation.Extra, knight, 0, knight.Sequence);
        duel.AddCard(CardLocation.Extra, jupredo, 0, bot.ExtraDeck.Count, (int)CardPosition.FaceUpAttack, jupredo.Id);
        duel.AddCard(CardLocation.MonsterZone, knight, 0, 5, (int)CardPosition.FaceUpAttack, knight.Id);
        Check(ai.OnSelectChain(new[] { jupredo }, new[] { Id.Jupredo * 16 + 2 }, new[] { false }) == 0,
            "Use the Jupredo search from the face-up Extra Deck");
        BeginLink(jupredo, Id.Jupredo * 16 + 2);
        duel.SolvingChainIndex = 1;
        ClientCard portal = DeckCard(Id.Terminus);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Change), portal }, 1, 1, HintMsg.AddToHand, false).Single() == portal,
            "Find Terminus with the normal summon available");
        duel.AddCard(CardLocation.Hand, portal, 0, bot.Hand.Count, portal.Position, portal.Id);
        Resolve();
        menu = Menu();
        OfferHandEffect(menu, Id.Terminus, Id.Terminus * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Extend after the successful Link search");
        BeginLink(LeaveHand(Id.Terminus, CardLocation.SpellZone), Id.Terminus * 16);
        duel.SolvingChainIndex = 1;
        ClientCard patron = DeckCard(Id.Patron);
        Check(ai.OnSelectCard(new[] { jupredo, patron }, 1, 1, HintMsg.ToGrave, false).Single() == patron,
            "Send Patron while preserving the face-up Pendulum");
        Grave(Id.Patron);
        Check(ai.OnSelectYesNo(Id.Terminus * 16 + 2), "Take the optional Fairy when the normal summon is unspent");
        var medius = DeckCard(Id.Medius);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Vidolium), medius }, 1, 1, HintMsg.AddToHand, false).Single() == medius,
            "Prefer the live Medius normal to the scale with Clockwork Knight on the field");
        Resolve();

        // After the Medius normal, Vidolium has revived Patron from the GY.
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        var body = Body(Id.Medius, 0);
        var revived = bot.Graveyard.Single(c => c.Id == Id.Patron);
        duel.RemoveCard(CardLocation.Grave, revived, 0, revived.Sequence);
        duel.AddCard(CardLocation.MonsterZone, revived, 0, 1, (int)CardPosition.FaceUpDefence, revived.Id);
        menu = Menu();
        OfferEffect(menu, revived, Id.Patron * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Convert Medius beside Knight after the Vidolia Link");
        BeginLink(revived, Id.Patron * 16);
        Check(ai.OnSelectCard(new[] { body }, 1, 1, HintMsg.Target, false).Single() == body,
            "Target the actual Medius before selecting an Xyz");
        duel.SolvingChainIndex = 1;
        ClientCard[] ranks = bot.ExtraDeck.Where(x => x.Id == Id.Diactorus).ToArray();
        Check(ranks.Contains(ai.OnSelectCard(ranks, 1, 1, HintMsg.SpSummon, false).Single()),
            "Choose a physical Diactorus for the level four");
        Resolve();
    }

    private static void PatronBridge(int block)
    {
        Start(1, Id.Patron, Id.Patron, Id.Vidolia, Id.Destruction, Id.AshBlossomJoyousSpring);
        if (block == 1) ResolveOpposingDrawEffect(23434538);
        var field = LeaveHand(Id.Vidolia, CardLocation.SpellZone, 5);
        BeginLink(field, Id.Vidolia * 16 + 1);
        duel.SolvingChainIndex = 1;
        var payment = LeaveHand(Id.Patron, CardLocation.Removed);
        payment.Position = (int)CardPosition.FaceDownDefence;
        var jupredo = Body(Id.Jupredo, 0);
        Resolve();
        if (block == 2)
        {
            for (int i = 0; i < 5; i++)
                Spell(i < 3 ? Id.InfiniteImpermanence : Id.CalledByTheGrave, i).Position = (int)CardPosition.FaceDownDefence;
        }
        if (block == 3 || block == 4)
        {
            ClientCard kristya = Opponent(Id.Kristya, 0);
            if (block == 4) typeof(ClientCard).GetProperty("Disabled").SetValue(kristya, 1, null);
        }
        MainPhase menu = Menu();
        Normal(menu, Id.Patron);
        var knight = bot.ExtraDeck.Single(c => c.Id == Id.Knight);
        if (block == 5 || block == 6)
        {
            menu.SpecialSummonableCards.Add(knight);
            if (block == 6) ResolveDroll();
        }
        MainPhaseAction move = ai.OnSelectIdleCmd(menu);
        if (block == 5)
        {
            Check(move.Action == Action.SpSummon && move.Index == 0,
                "With no Patron left in the Deck, find a compatible host for Destruction");
            Check(ai.OnSelectCard(new[] { jupredo }, 1, 1, HintMsg.LinkMaterial, false).Single() == jupredo,
                "Spend only the offered Jupredo");
            ai.CleanSelectMaterials();
            duel.RemoveCard(CardLocation.MonsterZone, jupredo, 0, 0);
            duel.RemoveCard(CardLocation.Extra, knight, 0, knight.Sequence);
            duel.AddCard(CardLocation.Extra, jupredo, 0, bot.ExtraDeck.Count, (int)CardPosition.FaceUpAttack, jupredo.Id);
            duel.AddCard(CardLocation.MonsterZone, knight, 0, 5, (int)CardPosition.FaceUpAttack, knight.Id);
            BeginLink(jupredo, Id.Jupredo * 16 + 2);
            duel.SolvingChainIndex = 1;
            var change = DeckCard(Id.Change);
            Check(ai.OnSelectCard(new[] { DeckCard(Id.Terminus), change }, 1, 1, HintMsg.AddToHand, false).Single() == change,
                "Find Change rather than a Terminus without a Patron to send");
            duel.AddCard(CardLocation.Hand, change, 0, bot.Hand.Count, change.Position, change.Id);
            Resolve();
            menu = Menu();
            OfferHandEffect(menu, Id.Change);
            Normal(menu, Id.Patron);
            Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Use Change before committing the normal summon");
            BeginLink(LeaveHand(Id.Change, CardLocation.SpellZone));
            duel.SolvingChainIndex = 1;
            var amalthe = DeckCard(Id.Amalthe);
            Check(ai.OnSelectCard(new[] { DeckCard(Id.Elara), amalthe }, 1, 1, HintMsg.Destroy, false).Single() == amalthe,
                "Destroy Amalthe in the Deck to enable its search");
            Resolve();
            Grave(Id.Change);
            BeginLink(Grave(Id.Amalthe), Id.Amalthe * 16);
            duel.SolvingChainIndex = 1;
            var elara = DeckCard(Id.Elara);
            Check(ai.OnSelectCard(new[] { DeckCard(Id.Drastea), elara }, 1, 1, HintMsg.AddToHand, false).Single() == elara,
                "Find Elara while the normal summon is intact");
            Resolve();
            return;
        }
        if (block > 0 && block < 4)
        {
            Check(move.Action == Action.ToEndPhase && !ai.HaveSelectedCards(),
                "Keep Patron with a draw effect, no equip slot or a live summon lock " + block);
            return;
        }

        Check(move.Action == Action.Summon && move.Index == 0,
            "With both Patrons drawn, normal the survivor beside Jupredo");
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        var patron = LeaveHand(Id.Patron, CardLocation.MonsterZone, 1);
        menu = Menu();
        OfferEffect(menu, patron, Id.Patron * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Use the remaining Patron for a live Jupiter");
        BeginLink(patron, Id.Patron * 16);
        Check(ai.OnSelectCard(new[] { jupredo }, 1, 1, HintMsg.Target, false).Single() == jupredo,
            "Target level ten Jupredo before resolving Patron");
        duel.SolvingChainIndex = 1;
        var options = bot.ExtraDeck.Where(c => c.Id == Id.Jupiter).ToArray();
        Check(options.Contains(ai.OnSelectCard(options, 1, 1, HintMsg.SpSummon, false).Single()),
            "Use one of the offered physical Jupiters");
        Resolve();
    }

    private static void GraflareioRecovery(int block)
    {
        Start(1, Id.Change, Id.Change, Id.InfiniteImpermanence, Id.InfiniteImpermanence);
        var rank = Body(Id.Graflareio, 0);
        Grave(Id.Adrasteia);
        if (block == 1)
        {
            BeginLink(rank, Id.Graflareio * 16 + 1);
            Resolve();
        }
        else NegateWithAsh(rank, Id.Graflareio * 16 + 1);
        if (block == 2) ResolveDroll();
        if (block == 3) ResolveOpposingDrawEffect(23434538);
        if (block == 4) Opponent(Id.FossilDyna, 0);
        var menu = Menu();
        OfferHandEffect(menu, Id.Change);
        var action = ai.OnSelectIdleCmd(menu);
        if (block > 0)
        {
            Check(action.Action != Action.Activate && !ai.HaveSelectedCards(),
                "Keep Change after a successful search or an interrupted recovery " + block);
            return;
        }
        Check(action.Action == Action.Activate, "Recover after Ash negates the paid Graflareio search");
        BeginLink(LeaveHand(Id.Change, CardLocation.SpellZone));
        duel.SolvingChainIndex = 1;
        var patron = DeckCard(Id.Patron);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Amalthe), rank, patron }, 1, 1, HintMsg.Destroy, false).Single() == patron,
            "Preserve Graflareio and destroy Patron from the actual deck choices");
        Resolve();
        BeginLink(Grave(Id.Patron), Id.Patron * 16 + 1);
        duel.SolvingChainIndex = 1;
        var raiders = DeckCard(Id.Raiders);
        Check(ai.OnSelectCard(new[] { DeckCard(Id.Change), raiders }, 1, 1, HintMsg.AddToHand, false).Single() == raiders,
            "Recover the missing Raiders after paying Patron");
        Resolve();
    }

    private static void FifthZone(int state)
    {
        Start(1, Id.CalledByTheGrave, Id.InfiniteImpermanence);
        var drastea = Body(Id.Drastea, 0);
        var regulus = Body(Id.Regulus, 1);
        Spell(Id.Vidolia, 5);
        Spell(Id.Raiders, 0);
        Spell(Id.Adrasteia, 1).SetEquipTarget(regulus);
        Spell(Id.Doomdurg, 2).SetEquipTarget(state == 1 ? regulus : drastea);
        Spell(state == 2 ? Id.CalledByTheGrave : Id.Destruction, 3).Position = (int)CardPosition.FaceDownDefence;
        if (state == 3) typeof(ClientCard).GetProperty("Disabled").SetValue(drastea, 1, null);
        if (state == 4)
        {
            foreach (var rank in bot.ExtraDeck.Where(c => c.Id == Id.Drastrius).ToList())
                bot.ExtraDeck.Remove(rank);
        }
        if (state == 5) Opponent(Id.Kristya, 0);
        if (state == 6) Body(Id.Drastrius, 2);
        var menu = Menu();
        foreach (var card in bot.Hand)
        {
            card.ActionIndex[(int)Action.SetSpell] = menu.SpellSetableCards.Count;
            menu.SpellSetableCards.Add(card);
        }
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        Check(state == 0 ? action.Action == Action.SetSpell && action.Index == 1 : action.Action == Action.ToEndPhase,
            "Use the last ordinary zone for Imperm only behind Destruction and a live equipped Drastea " + state);
    }

    private static void DirectLethal()
    {
        Start(3, Id.Terminus, Id.Change);
        ClientCard attacker = Body(Id.Regulus, 0);
        attacker.CanDirectAttack = true;
        duel.Fields[1].LifePoints = attacker.Attack;
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Terminus, Id.Terminus * 16);
        OfferHandEffect(menu, Id.Change);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase && !ai.HaveSelectedCards(),
            "Take lethal instead of allowing Terminus to restrict the attack");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        duel.BattlePhase.AttackableCards.Add(attacker);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0,
            "Attack directly with the available lethal body");
    }

    private static void GrantedAttack(bool overlay)
    {
        Start(3);
        ClientCard attacker = Body(overlay ? Id.Drastrius : Id.Elara, 0);
        if (overlay) attacker.RawOverlays.Add(Id.Doomdurg);
        else Spell(Id.Doomdurg, 0).SetEquipTarget(attacker);
        var fuel = Spell(Id.Raiders, 1);
        Opponent(Id.Jupiter, 0);
        int lethal = attacker.Attack + Math.Max(attacker.Level, attacker.Rank) * 100;
        duel.Fields[1].LifePoints = lethal;
        int desc = Id.Doomdurg * 16 + 1;
        MainPhase menu = Menu();
        OfferEffect(menu, attacker, desc);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, overlay
            ? "Use the material-granted direct attack through Jupiter"
            : "Use the equip-granted direct attack through Jupiter");
        BeginLink(attacker, desc);
        duel.SolvingChainIndex = 1;
        var costs = bot.SpellZone.Where(c => c != null).ToList();
        Check(ai.OnSelectCard(costs, 1, 1, HintMsg.Destroy, false).Single() == fuel,
            "Destroy the expendable face-up Raiders for the command");
        bot.SpellZone[1] = null;
        typeof(ClientCard).GetProperty("Attack").SetValue(attacker, lethal, null);
        attacker.CanDirectAttack = true;
        Resolve();
        Check(ai.OnSelectIdleCmd(Menu()).Action == Action.ToBattlePhase,
            "Enter battle once the observed effect makes a direct attack lethal");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        duel.BattlePhase.AttackableCards.Add(attacker);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && ai.OnSelectBattleDirectAttack(),
            "Take the legal direct attack through a surviving blocker");
    }

    private static void BattleTrigger(bool defender)
    {
        Start(3);
        ClientCard boss = Body(Id.Varudras, 0);
        boss.RawOverlays.Add(Id.Jupredo);
        ClientCard friend = Body(Id.Regulus, 1);
        ClientCard target = defender ? Opponent(Id.Jupiter, 0) : null;
        duel.Phase = DuelPhase.Damage;
        ai.OnNewPhase();
        bot.BattlingMonster = boss;
        duel.Fields[1].BattlingMonster = target;
        // The attacking trigger and negate share description 1. The attacking
        // trigger requires a material but goes straight to the destroy prompt.
        int desc = Id.Varudras * 16 + 1;
        Check(ai.OnSelectEffectYn(boss, desc) == defender,
            defender ? "Use the attacking Varudras trigger without an opposing chain"
                : "Decline the attack trigger when it could only destroy our field");
        if (!defender) return;
        BeginLink(boss, desc);
        duel.SolvingChainIndex = 1;
        Check(ai.OnSelectCard(new[] { friend, boss, target }, 1, 1, HintMsg.Destroy, false).Single() == target
            && boss.OverlayCount == 1 && !ai.HaveSelectedCards(),
            "Use the attack trigger's destroy hint and keep the last material");
        Resolve();
    }

    private static void FaceupTarget()
    {
        Start(3, Id.Change);
        ClientCard boss = Body(Id.Regulus, 0);
        ClientCard blocker = Opponent(Id.Jupiter, 0);
        ClientCard victim = Opponent(Id.Patron, 1);
        duel.Fields[1].LifePoints = boss.Attack - victim.Attack;
        MainPhase menu = Menu();
        OfferHandEffect(menu, Id.Change);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase, "Recognize lethal through the weaker opposing monster");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        duel.BattlePhase.AttackableCards.Add(boss);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        var target = ai.OnSelectCard(new[] { blocker, victim }, 1, 1, HintMsg.AttackTarget, true);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && target.Single() == victim,
            "Recheck the offered attack target before choosing the lower ATK");
        bot.BattlingMonster = boss;
        duel.Fields[1].BattlingMonster = victim;
        duel.Fields[1].MonsterZone[1] = null;
        var replacement = Opponent(Id.AshBlossomJoyousSpring, 2);
        Check(ai.OnSelectBattleReplay(), "Continue the attack when a legal lethal target replaces the first");
        target = ai.OnSelectCard(new[] { blocker, replacement }, 1, 1, HintMsg.AttackTarget, true);
        Check(target.Single() == replacement, "A battle replay chooses the newly offered victim");
    }

    private static void BudgetChecks()
    {
        OpenCompetition();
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
            Action fallback = Compete().Action;
            watch.Stop();
            Check(held > 0 && watch.ElapsedMilliseconds >= limit / 2 && watch.ElapsedMilliseconds < limit + 500
                && type.GetField("choice", flags).GetValue(ai.Executor) == null && (fallback == Action.Activate || fallback == Action.Summon),
                "Saturated search returns a tactical fallback within the queue budget (" + watch.ElapsedMilliseconds + " ms)");
            Check(gate.CurrentCount == 0, "A timed out waiter releases no foreign permit");
        }
        finally
        {
            if (held > 0) gate.Release(held);
        }
        Check(Compete().Action == Action.Summon && gate.CurrentCount == permits
            && type.GetField("choice", flags).GetValue(ai.Executor) != null,
            "An admitted search returns its permit and a real plan");

        var original = Stopwatch.StartNew();
        var offers = type.GetField("observedOffers", flags).GetValue(ai.Executor);
        var position = type.GetMethod("Observe", flags).Invoke(ai.Executor, null);
        Thread.Sleep(limit + 15);
        object expired = type.GetMethod("Search", flags).Invoke(null,
            new object[] { position, offers, original, CancellationToken.None });
        Check(expired == null, "Later search phases honor the original elapsed budget");

        // Install a real but unconnected client before the executor subscribes.
        var connection = new YGOClient();
        typeof(GameClient).GetProperty("Connection").SetValue(ai.Game, connection, null);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        ai.OnNewTurn();
        Check(Compete().Action == Action.Summon, "Plan before the connection retires");
        connection.Close();
        connection.Update();
        var cancellation = (CancellationTokenSource)type.GetField("disconnected", flags).GetValue(ai.Executor);
        Check(cancellation.IsCancellationRequested && ai.OnSelectIdleCmd(duel.MainPhase).Action == Action.ToEndPhase
            && !ai.HaveSelectedCards() && gate.CurrentCount == permits,
            "Disconnect cancels replay of the cached menu without leaking selections or permits");
        OpenCompetition();
        Check(Compete().Action == Action.Summon && gate.CurrentCount == permits,
            "A new duel plans independently of the disconnected one");
    }

    private static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        DecksManager.Init();
        deck = Deck.Load(args[1]);
        Check(DecksManager.HasDeck("DoomZ") && deck != null && deck.Cards.Count == 40
            && deck.ExtraCards.Count == 15, "DoomZ registration and 40/15 list");
        Interruption();
        UnderDroll();
        CompactRoutes();
        LifeBoundary(false, false);
        LifeBoundary(false, true);
        LifeBoundary(true, false);
        LifeBoundary(true, true);
        for (int state = 0; state < 4; ++state) NegateAndDetach(state);
        VidoliaCost();
        RaidersRecovery(false);
        RaidersRecovery(true);
        for (int state = 0; state < 5; ++state) VidoliaLink(state);
        for (int state = 0; state < 7; ++state) PatronBridge(state);
        for (int state = 0; state < 5; ++state) GraflareioRecovery(state);
        for (int state = 0; state < 7; ++state) FifthZone(state);
        DirectLethal();
        GrantedAttack(false);
        GrantedAttack(true);
        BattleTrigger(false);
        BattleTrigger(true);
        FaceupTarget();
        BudgetChecks();
        Console.WriteLine("Passed {0} DoomZ checks.", checks);
        return 0;
    }
}
