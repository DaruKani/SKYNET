using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.Network;
using YGOSharp.Network.Enums;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using Action = WindBot.Game.MainPhaseAction.MainAction;

// Synthetic offers against a compiled WindBot. Supply the Standard CDB and
// AI_Tachyon.ydk paths. Run beside WindBot.exe, its SQLite DLLs and Dialogs.
internal static class TachyonChecks
{
    private const int Infinity = 18294799, Spiral = 88774734, Cloud = 72705654, Primal = 45710945;
    private const int Seyfert = 15381421, Lubellion = 32731036, Magnamhut = 33854624, Baldrake = 72656408;
    private const int Seventh = 7477101, Regained = 34090915, Counter = 8038143, Destruction = 71083002;
    private const int Dragluxion = 44698398, Tachyon = 88177324, Neo = 68396121, Harbinger = 63767246;
    private const int Draglubion = 28400508, Numeron = 57314798, Satellite = 92362073, Sentry = 49678559;
    private const int Ash = 14558127, Droll = 94145021, Veiler = 97268402, Called = 24224830, Druiswurm = 6637331;
    private static Deck deck;
    private static int checks;
    private static Duel duel;
    private static ClientField bot;
    private static GameAI ai;

    private static void Check(bool success, string text)
    {
        if (!success)
            throw new InvalidOperationException("FAIL " + text);
        Console.WriteLine("PASS " + text);
        checks++;
    }

    private static ClientCard Make(int id, CardLocation location, int controller = 0)
    {
        var card = new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = controller };
        if (id == 0)
            return card;
        foreach (string field in new[] { "Type", "Level", "Attack", "Defense", "Attribute", "Race" })
            Set(card, field, (int)typeof(NamedCard).GetProperty(field).GetValue(card.Data, null));
        if (card.HasType(CardType.Xyz))
        {
            Set(card, "Rank", card.Level);
            Set(card, "Level", 0);
        }
        return card;
    }

    private static void Set(ClientCard card, string field, int value)
    {
        typeof(ClientCard).GetProperty(field).SetValue(card, value, null);
    }

    private static void SetupFields(int[] hand)
    {
        bot = duel.Fields[0];
        bot.Init(deck.Cards.Count - hand.Length, 0, 0);
        var remaining = deck.Cards.ToList();
        foreach (int id in hand)
        {
            NamedCard printing = remaining.First(c => c.Id == id || NamedCard.IsAltartAlias(c.Id, c.Alias) && c.Alias == id);
            remaining.Remove(printing);
            ClientCard card = Make(printing.Id, CardLocation.Hand);
            card.Sequence = bot.Hand.Count;
            bot.Hand.Add(card);
        }
        bot.SetInitialDeck(remaining);
        duel.Fields[1].Init(40, 0, 1);
        duel.Fields[1].LifePoints = bot.LifePoints = 8000;
        foreach (NamedCard card in deck.ExtraCards)
        {
            ClientCard extra = Make(card.Id, CardLocation.Extra);
            extra.Sequence = bot.ExtraDeck.Count;
            bot.ExtraDeck.Add(extra);
        }
    }

    private static void Start(int turn = 1, params int[] hand)
    {
        duel = new Duel { Turn = turn, Player = 0, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
        SetupFields(hand);
        ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "Tachyon", Dialog = "default" }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        ai.OnNewTurn();
        ai.OnNewPhase();
    }

    private static ClientCard Monster(int slot, int id)
    {
        ClientCard card = Make(id, CardLocation.MonsterZone);
        card.Sequence = slot;
        bot.MonsterZone[slot] = card;
        return card;
    }

    private static void Link(ClientCard card, int desc, bool solving)
    {
        duel.LastChainLocation = card.Location;
        ai.OnChaining(card, card.Controller);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, desc));
        duel.LastChainPlayer = card.Controller;
        duel.SolvingChainIndex = solving ? 1 : 0;
    }

    private static void Target(ClientCard card)
    {
        duel.CurrentChainInfo.Last().Targets.Add(card);
        duel.ChainTargets.Add(card);
        duel.LastChainTargets.Clear();
        duel.LastChainTargets.Add(card);
        duel.ChainTargetOnly.Clear();
        duel.ChainTargetOnly.Add(card);
    }

    private static void Move(ClientCard card, CardLocation destination, int slot = 0)
    {
        CardLocation source = card.Location;
        duel.RemoveCard(source, card, 0, card.Sequence);
        duel.AddCard(destination, card, 0, slot, (int)CardPosition.FaceUpAttack, card.Id);
        ai.OnMove(card, 0, (int)source, 0, (int)destination);
    }

    private static void EndLink(bool negated = false)
    {
        duel.SolvingChainIndex = 1;
        if (negated)
            duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(1);
        ai.OnChainEnd();
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.ChainTargets.Clear();
        duel.LastChainTargets.Clear();
        duel.ChainTargetOnly.Clear();
        duel.NegatedChainIndexList.Clear();
        duel.SolvingChainIndex = 0;
        duel.LastChainPlayer = -1;
        duel.LastChainLocation = 0;
    }

    private static int Pick(int hint, CardLocation location, params int[] ids)
    {
        var offered = ids.Select(id => Make(id, location)).ToList();
        return ai.OnSelectCard(offered, 1, 1, hint, false).Single().Id;
    }

    private static MainPhaseAction.MainAction Offer(int id)
    {
        duel.MainPhase = new MainPhase { CanEndPhase = true };
        duel.MainPhase.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == id));
        return ai.OnSelectIdleCmd(duel.MainPhase).Action;
    }

    private static void BasicPair()
    {
        Start();
        ClientCard infinity = Make(Infinity, CardLocation.Hand);
        Check(ai.OnSelectEffectYn(infinity, Infinity * 16), "Infinity on empty board");
        Link(infinity, Infinity * 16, false);
        Link(Make(Ash, CardLocation.Hand, 1), -1, true);
        Check(Pick(HintMsg.SpSummon, CardLocation.Deck, Primal, Spiral) == Spiral,
            "Resolving Infinity takes Spiral despite newer link");
        EndLink();
        ClientCard first = Monster(0, Infinity);
        Check(!ai.OnSelectEffectYn(infinity, Infinity * 16), "No second Infinity without a public 2000 ATK monster");
        Check(Offer(Dragluxion) == MainPhaseAction.MainAction.ToEndPhase && !ai.HaveSelectedCards(),
            "Missing material rejects pair without queued choices");
        ClientCard second = Monster(1, Spiral);
        Check(Offer(Dragluxion) == MainPhaseAction.MainAction.SpSummon, "Dragluxion with both eights");
        IList<ClientCard> selected = ai.OnSelectCard(new[] { second, first }, 2, 2, HintMsg.XyzMaterial, false);
        Check(selected.Count == 2 && selected.Contains(first) && selected.Contains(second), "Distinct offered pair");
        ai.CleanSelectMaterials();
        bot.MonsterZone[1] = null;
        ClientCard dragon = Monster(0, Dragluxion);
        dragon.RawOverlays.AddRange(new[] { Infinity, Spiral });
        Link(dragon, Dragluxion * 16, true);
        Check(ai.OnSelectEffectYn(dragon, -1), "Dragluxion accepts the generic single-trigger search");
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Seventh, Counter, Primal) == Primal,
            "Lone Infinity starter searches Primal without a spare card");
        EndLink();
        bot.Hand.Add(Make(Primal, CardLocation.Hand));
        Check(ai.OnSelectEffectYn(dragon, Dragluxion * 16 + 1), "Dragluxion accepts second effect");
        Link(dragon, Dragluxion * 16 + 1, true);
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Draglubion, Harbinger, Tachyon) == Tachyon,
            "Overlay 107 before 38");
        Check(ai.OnSelectYesNo(Dragluxion * 16 + 2)
            && Pick(HintMsg.XyzMaterial, CardLocation.Extra, Tachyon, Satellite) == Satellite, "Attach Satellite");
        EndLink();
        ClientCard boss = Monster(0, Tachyon);
        Check(ai.OnSelectEffectYn(bot.Hand[0], Primal * 16), "Primal follows 107");
        Link(bot.Hand[0], Primal * 16, true);
        Check(ai.OnSelectOption(new[] { Primal * 16 + 4, Primal * 16 + 3 }) == 1, "Primal selects own offered side");
        EndLink();
        bot.Hand.Clear();
        Link(Monster(1, Primal), Primal * 16 + 1, true);
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Seventh, Destruction, Counter) == Counter,
            "Mandatory Primal selects Transmigration without handler");
        EndLink();
        bot.Hand.Add(Make(Counter, CardLocation.Hand));
        Check(ai.OnSelectEffectYn(Make(Spiral, CardLocation.Grave), Spiral * 16), "Spiral returns for second Xyz");
        Monster(2, Spiral);
        Check(Offer(Harbinger) == MainPhaseAction.MainAction.SpSummon, "Second pair enables 38");
        ai.CleanSelectMaterials();
        duel.MainPhase = new MainPhase { CanEndPhase = true };
        duel.MainPhase.SpellSetableCards.Add(bot.Hand[0]);
        Check(ai.OnSelectIdleCmd(duel.MainPhase).Action == MainPhaseAction.MainAction.ToEndPhase, "Keep trap in hand with 107");
        Link(boss, Tachyon * 16, false);
        Check(!ai.OnSelectEffectYn(bot.Hand[0], -1), "Do not counter own chain");
        EndLink();
        Link(Make(Seventh, CardLocation.SpellZone, 1), -1, false);
        ClientCard hope = Monster(1, Harbinger);
        Check(ai.OnSelectChain(new[] { bot.Hand[0], hope }, new[] { -1, Harbinger * 16 }, new[] { false, false }) == 1,
            "Use 38 for opponent spell before spending Transmigration");
        EndLink();
        Link(Make(Ash, CardLocation.Hand, 1), -1, false);
        Check(ai.OnSelectEffectYn(bot.Hand[0], -1), "Transmigration against opposing effect");
    }

    private static void Extension()
    {
        Start();
        ClientCard dragon = Monster(0, Dragluxion);
        bot.Hand.Add(Make(Ash, CardLocation.Hand));
        Link(dragon, Dragluxion * 16, true);
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Primal, Counter, Seventh) == Seventh,
            "Spare card unlocks the Seyfert line");
        EndLink();
        ClientCard seventh = Make(Seventh, CardLocation.Hand);
        bot.Hand.Add(seventh);
        Check(ai.OnSelectEffectYn(seventh, -1), "Accept Seventh with spare card");
        Link(seventh, -1, false);
        Check(Pick(HintMsg.Confirm, CardLocation.Extra, Tachyon, Sentry) == Sentry,
            "Reveal 102 for a LIGHT Level 4");
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Cloud, Seyfert) == Seyfert
            && Pick(HintMsg.ToDeck, CardLocation.Hand, Seyfert, Ash) == Ash, "Keep searched Seyfert");
        EndLink();
        ClientCard seyfert = Monster(1, Seyfert);
        Check(ai.OnSelectEffectYn(seyfert, Seyfert * 16) && ai.OnAnnounceNumber(new[] { 8, 4 }) == 1,
            "Announce level four");
        Link(seyfert, Seyfert * 16, false);
        ClientCard other = Make(Cloud, CardLocation.Hand);
        other.OpParam1 = seyfert.OpParam1 = 4;
        Check(ai.OnSelectSum(new[] { other, seyfert }, new ClientCard[0], 4, 1, 2, HintMsg.ToGrave, true)
            .Single() == seyfert, "Pay with the field copy of Seyfert");
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Seyfert, Cloud) == Cloud, "Seyfert searches Cloudragon");
        EndLink();
        Link(Monster(1, Draglubion), Draglubion * 16, false);
        Check(Pick(HintMsg.RemoveXyz, CardLocation.Overlay, Spiral, Primal) == Primal,
            "Detach Primal for Seyfert recovery");
        Monster(0, Tachyon);
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Numeron, Harbinger) == Harbinger
            && Pick(HintMsg.XyzMaterial, CardLocation.Extra, Tachyon, Numeron) == Numeron,
            "Draglubion summons 38 and attaches 100");
        EndLink();
        duel.Turn = 3;
        ai.OnNewTurn();
        ai.OnNewPhase();
        duel.MainPhase.CanBattlePhase = true;
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Harbinger, Numeron) == Harbinger,
            "No route selection leaks to unrelated summon");
        Link(bot.MonsterZone[1], Draglubion * 16, true);
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Harbinger, Numeron) == Numeron
            && ai.OnSelectPosition(Numeron, new[] { CardPosition.FaceUpDefence, CardPosition.FaceUpAttack })
                == CardPosition.FaceUpAttack, "Open attack with Numeron in attack position");
    }

    private static void Bystial()
    {
        Start();
        bot.Hand.Add(Make(Ash, CardLocation.Hand));
        ClientCard primal = Monster(0, Primal);
        Link(primal, Primal * 16 + 1, true);
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Counter, Seventh) == Seventh, "Lone Primal seeks a second eight");
        EndLink();
        Link(Make(Seventh, CardLocation.SpellZone), -1, false);
        Check(Pick(HintMsg.Confirm, CardLocation.Extra, Sentry, Tachyon) == Tachyon, "Reveal 107 for Lubellion");
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Infinity, Primal, Lubellion) == Lubellion,
            "Seventh bridges into Lubellion");
        EndLink();
        ClientCard lubellion = Make(Lubellion, CardLocation.Grave);
        bot.Graveyard.Add(lubellion);
        bot.Graveyard.Add(Make(Seyfert, CardLocation.Grave));
        bot.Graveyard.Add(Make(Cloud, CardLocation.Grave));
        ClientCard mag = Make(Magnamhut, CardLocation.Hand);
        Check(ai.OnSelectEffectYn(mag, -1), "Bystial extends with legal cost");
        Link(mag, -1, false);
        Check(Pick(HintMsg.Remove, CardLocation.Grave, Lubellion, Seyfert, Cloud) == Cloud,
            "Keep both recovery targets");
        EndLink();
        Link(Monster(1, Magnamhut), -1, true);
        EndLink();
        duel.MainPhase.SpecialSummonableCards.Add(lubellion);
        Check(ai.OnSelectIdleCmd(duel.MainPhase).Action == MainPhaseAction.MainAction.SpSummon
            && ai.OnSelectCard(new[] { bot.MonsterZone[1] }, 1, 1, HintMsg.Release, false).Single().Id == Magnamhut,
            "Tribute Magnamhut for Lubellion");
        bot.SpellZone[0] = Make(Regained, CardLocation.SpellZone);
        bot.Graveyard.Add(Make(Primal, CardLocation.Grave));
        bot.Hand.Add(Make(Counter, CardLocation.Hand));
        ClientCard dragon = Monster(0, Dragluxion);
        bot.MonsterZone[1] = null;
        Link(dragon, Dragluxion * 16 + 1, true);
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Draglubion, Tachyon) == Tachyon,
            "Recoverable second Primal enables 107 recycling line");
        bot.Hand.Add(Make(Destruction, CardLocation.Hand));
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Tachyon, Draglubion) == Draglubion,
            "Use 97 for C107 when Destruction is already available");
        EndLink();
        bot.Hand.RemoveAt(2);
        Monster(0, Tachyon);
        ClientCard recovered = Make(Primal, CardLocation.Hand);
        Set(recovered, "Owner", 0);
        bot.Hand.Add(recovered);
        Check(ai.OnSelectEffectYn(recovered, Primal * 16), "Recovered Primal with replacement available");
        Link(recovered, Primal * 16, true);
        Check(ai.OnSelectOption(new[] { Primal * 16 + 3, Primal * 16 + 4 }) == 1,
            "Offer Primal to opponent for owner's second search");
        bot.Hand.Remove(recovered);
        duel.AddCard(CardLocation.MonsterZone, recovered, 1, 2, (int)CardPosition.FaceUpAttack, Primal);
        recovered.Controller = 1;
        ai.OnMove(recovered, 0, (int)CardLocation.Hand, 1, (int)CardLocation.MonsterZone);
        EndLink();
        Link(recovered, Primal * 16 + 1, false);
        Check(ai.OnSelectChain(new[] { bot.Hand[0], bot.Hand[1] }, new[] { 0, 0 }, new[] { false, false }) == -1,
            "Do not spend Ash or Transmigration against our gifted Primal's search");
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Counter, Destruction) == Destruction,
            "Owner search during opposing Primal link");
        EndLink();
        duel.Phase = DuelPhase.End;
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Baldrake, Primal) == Primal,
            "Delayed Magnamhut search for next turn");
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Baldrake, Primal) == Baldrake,
            "Only consume delayed search once");
        duel.Turn++;
        duel.Player = 1;
        duel.Phase = DuelPhase.Draw;
        ai.OnNewTurn();
        var replacement = Make(Primal, CardLocation.Hand);
        bot.Hand.Add(replacement);
        Check(ai.OnSelectEffectYn(replacement, Primal * 16), "Primal on opponent turn after reset");

        Start(1, Ash);
        var foreign = Make(Primal, CardLocation.MonsterZone, 1);
        Set(foreign, "Owner", 1);
        duel.Fields[1].MonsterZone[0] = foreign;
        Monster(0, Tachyon);
        Link(foreign, Primal * 16 + 1, false);
        Check(ai.OnSelectChain(new[] { bot.Hand[0] }, new[] { 0 }, new[] { false }) == 0,
            "Use Ash on a Primal search benefiting the opposing owner");
        EndLink();
    }

    private static void Interruptions()
    {
        Start();
        ClientCard dragon = Monster(0, Dragluxion);
        dragon.RawOverlays.AddRange(new[] { Infinity, Spiral });
        Set(dragon, "Disabled", 1);
        Check(!ai.OnSelectEffectYn(dragon, Dragluxion * 16 + 1) && !ai.HaveSelectedCards(),
            "Disabled Dragluxion avoids detach");
        Set(dragon, "Disabled", 0);
        Link(Make(Droll, CardLocation.Hand, 1), -1, true);
        EndLink();
        Check(!ai.OnSelectEffectYn(dragon, Dragluxion * 16)
            && !ai.OnSelectEffectYn(dragon, -1) && ai.OnSelectEffectYn(dragon, Dragluxion * 16 + 1), "Droll blocks search but allows overlay");
        Link(dragon, Dragluxion * 16 + 1, true);
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Tachyon, Harbinger) == Harbinger,
            "Harbinger after a failed search without Transmigration");
        EndLink();
        ai.OnNewTurn();
        Check(ai.OnSelectEffectYn(dragon, Dragluxion * 16), "Search available after reset");
        Link(Monster(1, Magnamhut), -1, true);
        EndLink(true);
        duel.Phase = DuelPhase.End;
        Monster(0, Tachyon);
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Baldrake, Primal) == Baldrake,
            "Negated Magnamhut creates no delayed prompt");
        Start();
        ClientCard seventh = Make(Seventh, CardLocation.Hand);
        bot.Hand.Add(seventh);
        Check(!ai.OnSelectEffectYn(seventh, -1) && !ai.HaveSelectedCards(), "No spare card for Seventh");
        ClientCard hidden = Make(0, CardLocation.MonsterZone, 1);
        hidden.Position = (int)CardPosition.FaceDownDefence;
        duel.Fields[1].MonsterZone[0] = hidden;
        Monster(0, Seyfert);
        Check(!ai.OnSelectEffectYn(Make(Infinity, CardLocation.Hand), Infinity * 16),
            "Unknown set monster does not enable Infinity");
    }

    private static void RecoveryAndBattle()
    {
        Start();
        ClientCard dragon = Monster(0, Dragluxion);
        bot.Hand.Add(Make(Lubellion, CardLocation.Hand));
        Link(dragon, Dragluxion * 16, true);
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Primal, Seventh, Cloud) == Cloud,
            "Lubellion in hand unlocks the Cloudragon extension");
        EndLink();
        ClientCard cloud = Make(Cloud, CardLocation.Hand);
        Check(ai.OnSelectEffectYn(cloud, Cloud * 16) && !ai.OnSelectEffectYn(cloud, Cloud * 16 + 2),
            "Special summon searched Cloudragon instead of wasting it as material");
        Check(ai.OnSelectEffectYn(Monster(1, Cloud), Cloud * 16 + 1), "Tribute Cloudragon for Primal");
        Link(bot.MonsterZone[1], Cloud * 16 + 1, true);
        Check(Pick(HintMsg.SpSummon, CardLocation.Deck, Primal) == Primal, "Primal is the offered recruit");
        EndLink();
        ClientCard harbinger = Monster(1, Harbinger);
        duel.LastSummonedCards.Add(harbinger);
        Check(ai.OnSelectEffectYn(Make(Cloud, CardLocation.Grave), Cloud * 16 + 2),
            "Attach Cloudragon from grave to 38");

        Start();
        Monster(0, Seyfert);
        Monster(1, Cloud);
        Check(Offer(Satellite) == MainPhaseAction.MainAction.SpSummon, "Two stranded small Dragons enable Satellite");
        ai.CleanSelectMaterials();
        Monster(2, Seyfert);
        duel.Fields[1].MonsterZone[0] = Make(Harbinger, CardLocation.MonsterZone, 1);
        Check(Offer(Sentry) == MainPhaseAction.MainAction.SpSummon, "Three LIGHT fours and an enemy enable Sentry");
        ai.CleanSelectMaterials();
        bot.Hand.Add(Make(Seventh, CardLocation.Hand));
        Check(Offer(Sentry) == MainPhaseAction.MainAction.ToEndPhase && !ai.HaveSelectedCards(),
            "Preserve Sentry to reveal for Seventh");

        Start();
        ClientCard boss = Monster(0, 88177325);
        Check(boss.Id == Tachyon && boss.RawId != boss.Id, "Alternate 107 uses the canonical effect ID");
        ClientCard satellite = Make(Satellite, CardLocation.Grave);
        ClientCard threat = Make(Harbinger, CardLocation.MonsterZone, 1);
        duel.Fields[1].MonsterZone[0] = threat;
        duel.Turn = 3;
        duel.Phase = DuelPhase.BattleStart;
        Check(ai.OnSelectEffectYn(boss, Tachyon * 16), "Use 107 against an opposing effect monster");
        Check(!ai.OnSelectEffectYn(satellite, Satellite * 16), "Wait for battle before spending Satellite");
        bot.BattlingMonster = boss;
        duel.Fields[1].BattlingMonster = threat;
        Check(ai.OnSelectEffectYn(satellite, Satellite * 16), "Boost battling 107 with Satellite");
        Link(satellite, Satellite * 16, false);
        Check(ai.OnSelectCard(new[] { Monster(1, Harbinger), boss }, 1, 1, HintMsg.Faceup, false).Single() == boss,
            "Select the offered battling Dragon");
        EndLink();
        ClientCard destruction = Make(Destruction, CardLocation.Hand);
        Check(!ai.OnSelectEffectYn(destruction, Destruction * 16), "Decline Destruction when nothing is negated");
        Set(threat, "Disabled", 1);
        Check(ai.OnSelectEffectYn(destruction, Destruction * 16), "Destroy negated opponent cards");
        bot.Graveyard.Add(Make(Counter, CardLocation.Grave));
        Check(ai.OnSelectEffectYn(destruction, Destruction * 16 + 1), "Recycle spent Transmigration");
        Link(destruction, Destruction * 16 + 1, false);
        Check(Pick(HintMsg.AddToHand, CardLocation.Grave, Primal, Counter) == Counter,
            "Recycle trap before Primal");
        EndLink();

        Start();
        ClientCard neo = Monster(0, Neo);
        duel.Turn = 3;
        duel.MainPhase.CanBattlePhase = true;
        duel.Fields[1].MonsterZone[0] = Make(Cloud, CardLocation.MonsterZone, 1);
        duel.Fields[1].MonsterZone[1] = Make(Seyfert, CardLocation.MonsterZone, 1);
        Check(!ai.OnSelectEffectYn(neo, Neo * 16 + 1), "Do not tribute bosses for extra attacks");
        Monster(1, Cloud);
        Monster(2, Seyfert);
        Check(ai.OnSelectEffectYn(neo, Neo * 16 + 1), "Multiple attacks against two beatable monsters");
        Link(neo, Neo * 16 + 1, false);
        var chosen = ai.OnSelectCard(new[] { Monster(3, Tachyon), bot.MonsterZone[1], bot.MonsterZone[2] },
            2, 2, HintMsg.Release, false);
        Check(chosen.Count == 2 && !chosen.Any(c => c.Id == Tachyon), "C107 keeps the live counter enabler");
        EndLink();
        Link(Make(Draglubion, CardLocation.MonsterZone), Draglubion * 16, true);
        bot.MonsterZone[0] = bot.MonsterZone[3] = null;
        duel.Turn = 1;
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Harbinger, Neo) == Neo
            && Pick(HintMsg.XyzMaterial, CardLocation.Extra, Harbinger, Tachyon) == Tachyon,
            "Draglubion pairs C107 with 107");
    }

    private static void InterruptedStarterAndBystials()
    {
        Start();
        var infinity = Make(Infinity, CardLocation.Hand);
        var seventh = Make(Seventh, CardLocation.Hand);
        bot.Hand.Add(infinity);
        bot.Hand.Add(seventh);
        Check(ai.OnSelectEffectYn(infinity, Infinity * 16), "Infinity is a valid opening");
        Link(infinity, Infinity * 16, true);
        EndLink(true);
        Check(!ai.OnSelectEffectYn(infinity, Infinity * 16) && ai.OnSelectEffectYn(seventh, -1),
            "After Ash the unused normal summon remains live");
        Link(seventh, -1, false);
        Check(Pick(HintMsg.Confirm, CardLocation.Extra, Tachyon, Sentry) == Sentry,
            "Do not search another spent Infinity");
        EndLink();
        ai.OnNewTurn();
        Check(ai.OnSelectEffectYn(infinity, Infinity * 16), "Infinity use resets next turn");

        Start();
        int druiswurm = 6637331;
        ClientCard recovered = Make(Magnamhut, CardLocation.Grave);
        bot.Graveyard.Add(recovered);
        ClientCard regained = Make(Regained, CardLocation.SpellZone);
        bot.SpellZone[0] = regained;
        duel.Player = 1;
        Check(ai.OnSelectEffectYn(regained, Regained * 16 + 1), "Regained revives a Bystial");
        Link(regained, Regained * 16 + 1, false);
        Check(Pick(HintMsg.SpSummon, CardLocation.Grave, druiswurm, Magnamhut) == Magnamhut,
            "Regained restores the End Phase search");
        EndLink();
        Check(ai.OnSelectEffectYn(regained, Regained * 16), "Regained recycles a banished Dragon");
        ClientCard baldrake = Monster(0, Baldrake);
        ClientCard boss = Monster(1, Tachyon);
        ClientCard threat = Make(Neo, CardLocation.MonsterZone, 1);
        duel.Fields[1].MonsterZone[0] = threat;
        Check(!ai.OnSelectEffectYn(baldrake, Baldrake * 16 + 1),
            "Baldrake does not spend the sole counter enabler");
        ClientCard expendable = Monster(2, druiswurm);
        Check(ai.OnSelectEffectYn(baldrake, Baldrake * 16 + 1), "Baldrake accepts Druiswurm as cost");
        Link(baldrake, Baldrake * 16 + 1, false);
        Check(ai.OnSelectCard(new[] { boss, expendable }, 1, 1, HintMsg.Release, false).Single() == expendable,
            "Tribute Druiswurm before a boss");
        Check(ai.OnSelectCard(new[] { threat }, 1, 1, HintMsg.Remove, false).Single() == threat,
            "Remove the offered enemy summon");
        EndLink();
        Check(ai.OnSelectEffectYn(Make(druiswurm, CardLocation.Grave), -1),
            "Druiswurm trigger after the tribute");
    }

    private static void StrandedLubellion()
    {
        Start();
        ClientCard magnamhut = Make(Magnamhut, CardLocation.Hand);
        bot.Hand.Add(magnamhut);
        bot.Graveyard.Add(Make(Lubellion, CardLocation.Grave));
        bot.Hand.Add(Make(Infinity, CardLocation.Hand));
        Check(!ai.OnSelectEffectYn(magnamhut, -1), "Keep a live Infinity opening");
        bot.Hand.RemoveAt(1);
        Check(ai.OnSelectEffectYn(magnamhut, -1), "Convert stranded Lubellion into a Dragon search");
        Link(Make(Ash, CardLocation.Hand, 1), -1, false);
        Check(!ai.OnSelectEffectYn(magnamhut, -1), "Do not interrupt a chain for idle recovery");
        EndLink();
        bot.Hand.Clear();
        Link(Monster(0, Magnamhut), -1, true);
        EndLink();
        duel.Phase = DuelPhase.End;
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Baldrake, Infinity, Seyfert) == Seyfert,
            "Find a normal starter when the lone Bystial blocks Infinity");
        Start();
        Link(Make(Droll, CardLocation.Hand, 1), -1, true);
        EndLink();
        bot.Graveyard.Add(Make(Lubellion, CardLocation.Grave));
        Check(!ai.OnSelectEffectYn(Make(Magnamhut, CardLocation.Hand), -1),
            "Do not banish the only Lubellion for a locked search");
    }

    private static MainPhaseAction.MainAction OfferSetCounter()
    {
        duel.MainPhase = new MainPhase { CanEndPhase = true };
        duel.MainPhase.SpellSetableCards.Add(bot.Hand.First(c => c.Id == Counter));
        return ai.OnSelectIdleCmd(duel.MainPhase).Action;
    }

    private static void DelayedRecovery()
    {
        Start();
        Monster(0, Tachyon);
        Monster(1, Primal);
        var seyfert = Make(Seyfert, CardLocation.Grave);
        var spiral = Make(Spiral, CardLocation.Grave);
        bot.Graveyard.Add(seyfert);
        bot.Graveyard.Add(spiral);
        bot.Graveyard.Add(Make(Infinity, CardLocation.Grave));
        duel.MainPhase = new MainPhase { CanEndPhase = true };
        duel.MainPhase.ActivableCards.Add(seyfert);
        duel.MainPhase.ActivableDescs.Add(Seyfert * 16 + 1);
        duel.MainPhase.ActivableIndexes.Add(0);
        duel.MainPhase.ActivableCards.Add(spiral);
        duel.MainPhase.ActivableDescs.Add(Spiral * 16);
        duel.MainPhase.ActivableIndexes.Add(1);
        var action = ai.OnSelectIdleCmd(duel.MainPhase);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1, "Extend with Spiral before recycling Infinity");
        duel.MainPhase = new MainPhase { CanEndPhase = true };
        duel.MainPhase.ActivableCards.Add(seyfert);
        duel.MainPhase.ActivableDescs.Add(Seyfert * 16 + 1);
        duel.MainPhase.ActivableIndexes.Add(0);
        action = ai.OnSelectIdleCmd(duel.MainPhase);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0, "Seyfert recovers Infinity if the extension is unavailable");

        Start();
        Monster(0, Neo);
        bot.Hand.Add(Make(Counter, CardLocation.Hand));
        Check(OfferSetCounter() == MainPhaseAction.MainAction.ToEndPhase, "Protect a lone counter without Primal");
        bot.Hand.Add(Make(Primal, CardLocation.Hand));
        Check(OfferSetCounter() == MainPhaseAction.MainAction.SetSpell, "Set one counter as insurance for Primal");
        bot.SpellZone[0] = Make(Counter, CardLocation.SpellZone);
        Check(OfferSetCounter() == MainPhaseAction.MainAction.ToEndPhase, "Hold the second counter");
        bot.SpellZone[0] = null;
        Monster(1, Tachyon);
        Check(OfferSetCounter() == MainPhaseAction.MainAction.ToEndPhase, "Multiple Tachyon Xyz monsters keep the counter live in hand");

        Start();
        var regained = Make(Regained, CardLocation.SpellZone);
        bot.SpellZone[0] = regained;
        bot.Banished.Add(Make(Seyfert, CardLocation.Removed));
        Check(ai.OnSelectEffectYn(regained, -1), "Regained accepts a single optional recycle trigger");
        Check(!ai.OnSelectEffectYn(regained, Regained * 16 + 1), "Do not revive without a Bystial");
        while (bot.Deck.Count > 1)
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
        Check(!ai.OnSelectEffectYn(regained, -1), "Avoid an ambiguous draw at low deck count");
    }

    private static MainPhase Menu()
    {
        return duel.MainPhase = new MainPhase
        {
            CanEndPhase = true,
            CanBattlePhase = duel.Turn > 1 && duel.Phase == DuelPhase.Main1
        };
    }

    private static void Activate(MainPhase menu, ClientCard card, int desc)
    {
        menu.ActivableIndexes.Add(menu.ActivableCards.Count);
        menu.ActivableCards.Add(card);
        menu.ActivableDescs.Add(desc);
    }

    private static void OfferRanks(MainPhase menu, params int[] ids)
    {
        foreach (int id in ids)
        {
            ClientCard card = bot.ExtraDeck.First(c => c.Id == id);
            card.ActionIndex[(int)Action.SpSummon] = menu.SpecialSummonableCards.Count;
            menu.SpecialSummonableCards.Add(card);
        }
    }

    private static void OpenCompetition()
    {
        Start(1, Infinity, Seventh, Seyfert, Counter, Ash);
    }

    private static MainPhaseAction Compete()
    {
        MainPhase menu = Menu();
        menu.SummonableCards.Add(bot.Hand.First(c => c.Id == Seyfert));
        Activate(menu, bot.Hand.First(c => c.Id == Seventh), 0);
        Activate(menu, bot.Hand.First(c => c.Id == Infinity), Infinity * 16);
        return ai.OnSelectIdleCmd(menu);
    }

    private static void OpposingSummon()
    {
        duel.LastSummonPlayer = 1;
        duel.Fields[1].MonsterZone[0] = Make(Seyfert, CardLocation.MonsterZone, 1);
        duel.LastSummonedCards.Add(duel.Fields[1].MonsterZone[0]);
    }

    // Route 03 follow-up after the opponent summons. Regained targets at
    // activation, so Baldrake must leave both a monster and a zone for it.
    private static ClientCard RegainedRevival(int spare = 0, int zones = 2, bool generic = false, bool neo = false)
    {
        int[] cards = { Baldrake, Regained, Magnamhut, spare, zones == 1 || neo ? Primal : 0 };
        Start(2, cards.Where(id => id != 0).ToArray());
        duel.Player = 1;
        var regained = bot.Hand[1];
        var mag = bot.Hand[2];
        Move(regained, CardLocation.SpellZone);
        Move(mag, CardLocation.Grave);
        if (spare != 0) Move(bot.Hand[1], CardLocation.Grave);
        Move(bot.ExtraDeck.First(c => c.Id == (neo ? Neo : Tachyon)), CardLocation.MonsterZone, 0);
        Move(bot.ExtraDeck.First(c => c.Id == Draglubion), CardLocation.MonsterZone, 1);
        if (neo)
        {
            Move(bot.Hand[1], CardLocation.MonsterZone, 2);
            Move(bot.ExtraDeck.First(c => c.Id == Satellite), CardLocation.Grave);
        }
        else if (zones <= 2)
            Move(bot.ExtraDeck.First(c => c.Id == Harbinger), CardLocation.MonsterZone, 2);
        if (zones == 1) Move(bot.Hand[1], CardLocation.MonsterZone, 3);
        OpposingSummon();
        int desc = Regained * 16 + 1;
        Check(ai.OnSelectEffectYn(regained, generic ? -1 : desc), "Accept Regained on the opposing summon");
        Link(regained, generic ? 0 : desc, false);
        var targets = bot.Graveyard.Where(c => c.Id == Magnamhut || c.Id == Druiswurm).Reverse().ToList();
        Check(ai.OnSelectCard(targets, 1, 1, HintMsg.SpSummon, false).Single() == mag,
            "Regained targets the exact Magnamhut for its delayed search");
        Target(mag);
        return mag;
    }

    private static int OfferBaldrake()
    {
        return ai.OnSelectChain(new[] { bot.Hand.Single(c => c.Id == Baldrake) }, new[] { 0 }, new[] { false });
    }

    private static void RegainedTargets()
    {
        RegainedRevival();
        Check(OfferBaldrake() == -1 && !ai.HaveSelectedCards(), "Hold Baldrake with only Regained's target");
        RegainedRevival(Lubellion, neo: true);
        Check(OfferBaldrake() == 0, "Opening six can deploy both Bystials alongside Neo");
        Link(bot.Hand.Single(), 0, false);
        Check(ai.OnSelectCard(bot.Graveyard.ToList(), 1, 1, HintMsg.Remove, false).Single().Id == Lubellion,
            "Leave Magnamhut for Regained and Galaxy Satellite Dragon for battle");
        foreach (int id in new[] { Magnamhut, Lubellion, Druiswurm, Veiler })
        {
            foreach (bool reverse in new[] { false, true })
            {
                var mag = RegainedRevival(id == Magnamhut ? 0 : id, generic: reverse);
                var spare = id == Magnamhut ? Make(id, CardLocation.Grave, 1) : bot.Graveyard.Last();
                if (spare.Controller == 1) duel.Fields[1].Graveyard.Add(spare);
                if (reverse)
                {
                    // Book of Moon changes the latest target, not Regained's earlier one.
                    Link(Make(14087893, CardLocation.SpellZone, 1), 0, false);
                    Target(bot.MonsterZone[0]);
                }
                Check(OfferBaldrake() == 0, "Baldrake can use the independent " + spare.Name);
                Link(bot.Hand.Single(), 0, false);
                var offered = reverse ? new[] { spare, mag } : new[] { mag, spare };
                Check(ai.OnSelectCard(offered, 1, 1, HintMsg.Remove, false).Single() == spare && !ai.HaveSelectedCards(),
                    "Banish " + spare.Name + " without taking Regained's Magnamhut" + (reverse ? " across a later link" : ""));
            }
        }

        var reserved = RegainedRevival(Lubellion, zones: 1);
        Check(OfferBaldrake() == -1 && !ai.HaveSelectedCards(), "Reserve the final main zone for Regained");
        Link(Make(Called, CardLocation.SpellZone, 1), 0, false);
        Target(reserved);
        duel.SolvingChainIndex = 2;
        Move(reserved, CardLocation.Removed);
        ai.OnChainSolved(2);
        EndLink();
        Check(OfferBaldrake() == 0 && !ai.HaveSelectedCards(), "After Called removes Magnamhut the last zone is free");
        Link(bot.Hand.Single(), 0, false);
        Check(ai.OnSelectCard(bot.Graveyard.ToList(), 1, 1, HintMsg.Remove, false).Single().Id == Lubellion,
            "A fresh chain takes the surviving target after Regained lost its own");
    }

    private static void ThirdBystial(int zones, int spare)
    {
        var mag = RegainedRevival(spare == Lubellion ? Lubellion : 0, zones);
        var baldrake = bot.Hand.Single();
        var druis = Make(Druiswurm, CardLocation.Hand);
        bot.Hand.Add(druis);
        var enemy = duel.Fields[1].Graveyard;
        enemy.Add(Make(Veiler, CardLocation.Grave, 1));
        if (spare == Veiler) enemy.Add(Make(Veiler, CardLocation.Grave, 1));
        Check(ai.OnSelectChain(new[] { baldrake, druis }, new[] { 0, 0 }, new[] { false, false }) == 1,
            "Druiswurm can chain to Regained with an opposing target");
        Link(druis, 0, false);
        var offered = bot.Graveyard.Concat(enemy).ToList();
        var booked = ai.OnSelectCard(offered, 1, 1, HintMsg.Remove, false).Single();
        Check(enemy.Contains(booked), "Druiswurm targets the opposing graveyard");
        Target(booked);
        if (zones < 3 || spare == 0)
        {
            Check(OfferBaldrake() == -1 && !ai.HaveSelectedCards(), zones < 3
                ? "Keep the last two zones for both earlier summons"
                : "Decline the third link when both targets are spoken for");
            return;
        }
        Check(OfferBaldrake() == 0, "Take the third link with three targets and three zones");
        Link(baldrake, 0, false);
        var selected = ai.OnSelectCard(offered, 1, 1, HintMsg.Remove, false).Single();
        Check(selected == offered.Single(c => c != booked && c != mag) && !ai.HaveSelectedCards(),
            "Baldrake leaves both earlier targets and takes the spare " + selected.Name);
    }

    private static void ResolveDroll(bool negated = false)
    {
        var droll = Make(Droll, CardLocation.Grave, 1);
        duel.Fields[1].Graveyard.Add(droll);
        Link(droll, Droll * 16, true);
        EndLink(negated);
    }

    private static void RegainedAfterDroll()
    {
        foreach (bool revive in new[] { false, true })
        {
            Start(2, Regained, Magnamhut);
            duel.Player = 1;
            var regained = bot.Hand[0];
            var mag = bot.Hand[1];
            Move(regained, CardLocation.SpellZone);
            if (revive) Move(mag, CardLocation.Grave);
            ResolveDroll();
            OpposingSummon();
            Check(!ai.OnSelectEffectYn(regained, Regained * 16), "Droll prevents Regained recycling for a draw");
            Check(ai.OnSelectEffectYn(regained, -1) == revive && !ai.HaveSelectedCards(), revive
                ? "Accept an unlabelled Regained revival under Droll" : "Droll leaves no trigger without a Bystial");
            if (!revive) continue;
            Link(regained, Regained * 16 + 1, false);
            Check(ai.OnSelectCard(bot.Graveyard.ToList(), 1, 1, HintMsg.SpSummon, false).Single() == mag,
                "The revival under Droll targets Magnamhut");
            Target(mag);
            Move(mag, CardLocation.MonsterZone);
            EndLink();
            duel.Turn++;
            duel.Player = 0;
            duel.LastSummonPlayer = -1;
            duel.LastSummonedCards.Clear();
            ai.OnNewTurn();
            ai.OnNewPhase();
            bot.Banished.Add(Make(Cloud, CardLocation.Removed));
            Check(ai.OnSelectEffectYn(regained, Regained * 16), "Regained can recycle again after Droll expires");
        }
    }

    private static void RegainedAfterEarlierTrigger()
    {
        Start(2, Regained, Magnamhut, Druiswurm);
        duel.Player = 1;
        var regained = bot.Hand[0];
        var mag = bot.Hand[1];
        var druis = bot.Hand[2];
        Move(regained, CardLocation.SpellZone);
        Move(mag, CardLocation.Grave);
        Move(druis, CardLocation.Grave);
        ResolveDroll();
        Check(!ai.OnSelectEffectYn(regained, -1), "No generic revival under Droll without a summon");

        var opposingMag = Make(Magnamhut, CardLocation.MonsterZone, 1);
        duel.Fields[1].MonsterZone[0] = opposingMag;
        duel.Fields[1].Graveyard.Add(Make(Lubellion, CardLocation.Grave, 1));
        duel.LastSummonedCards.Add(opposingMag);
        duel.LastSummonPlayer = 1;
        Link(opposingMag, 0, false);
        // GameBehavior.OnChaining resets this *after* notifying the executor.
        duel.LastSummonPlayer = -1;
        Check(!ai.OnSelectEffectYn(regained, Regained * 16),
            "An earlier summon trigger does not unlock the Regained draw under Droll");
        Check(ai.OnSelectEffectYn(regained, -1) && !ai.HaveSelectedCards(),
            "Revive under Droll after the opposing Magnamhut takes the first link");
        // The same wire trigger (221) is normalized to 0 in SelectChain,
        // where the engine supplies a timing mask. An idle offer has none.
        Check(ai.OnSelectChain(new[] { regained }, new[] { 0 }, new[] { false }, 0) == 0,
            "Regained also accepts the chain prompt for the same opposing summon");
        Check(ai.OnSelectChain(new[] { regained }, new[] { Regained * 16 }, new[] { false }, 0) == -1
            && ai.OnSelectChain(new[] { regained }, new[] { 0 }, new[] { false }) == -1,
            "Reject the explicit draw and a zero description without chain timing");
        Link(regained, Regained * 16 + 1, false);
        Check(ai.OnSelectCard(new[] { druis, mag }, 1, 1, HintMsg.SpSummon, false).Single() == mag,
            "The second link targets our own Magnamhut");
        Target(mag);
        duel.SolvingChainIndex = 2;
        Move(mag, CardLocation.MonsterZone);
        ai.OnChainSolved(2);
        EndLink();
        // Probe stale context with a spare valid target and the old public
        // summon still in LastSummonedCards. No second activation is assumed.
        Check(!ai.OnSelectEffectYn(regained, -1), "Forget the earlier summon at chain end");
        duel.LastSummonedCards.Clear();
        duel.LastSummonedCards.Add(mag);
        duel.LastSummonPlayer = 0;
        Check(!ai.OnSelectEffectYn(regained, -1)
            && ai.OnSelectChain(new[] { regained }, new[] { 0 }, new[] { false }, 0) == -1,
            "Our own summon does not enable Regained");

        Start(1, Regained, Magnamhut, Primal);
        regained = bot.Hand[0];
        Move(regained, CardLocation.SpellZone);
        Move(bot.Hand[0], CardLocation.Grave);
        Move(bot.ExtraDeck.First(c => c.Id == Tachyon), CardLocation.MonsterZone);
        ResolveDroll();
        var gift = bot.Hand.Single();
        duel.RemoveCard(CardLocation.Hand, gift, 0, gift.Sequence);
        duel.AddCard(CardLocation.MonsterZone, gift, 1, 1, (int)CardPosition.FaceUpAttack, Primal);
        ai.OnMove(gift, 0, (int)CardLocation.Hand, 1, (int)CardLocation.MonsterZone);
        duel.LastSummonedCards.Add(gift);
        duel.LastSummonPlayer = 1;
        Check(!ai.OnSelectEffectYn(regained, -1), "We summoned the gifted Primal despite its opposing controller");
        Monster(1, Neo);
        Monster(2, Harbinger);
        Monster(3, Draglubion);
        Monster(4, Spiral);
        duel.LastSummonedCards.Clear();
        duel.Fields[1].MonsterZone[0] = Make(Baldrake, CardLocation.MonsterZone, 1);
        duel.LastSummonedCards.Add(duel.Fields[1].MonsterZone[0]);
        Check(!ai.OnSelectEffectYn(regained, -1), "An opposing summon cannot open a sixth main zone");
    }

    private static void Packet(GameBehavior behavior, GameMessage message, System.Action<BinaryWriter> payload = null)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write((byte)StocMessage.GameMsg);
            writer.Write((byte)message);
            if (payload != null) payload(writer);
            stream.Position = 0;
            using (var input = new BinaryReader(stream))
                behavior.OnPacket(input);
        }
    }

    private static void WriteCard(BinaryWriter writer, byte seat, ClientCard card)
    {
        writer.Write(card.RawId);
        writer.Write(seat);
        writer.Write((byte)card.Location);
        writer.Write((byte)card.Sequence);
        writer.Write((byte)card.Position);
    }

    private static void ChainPacket(GameBehavior behavior, byte seat, ClientCard card, int desc)
    {
        Packet(behavior, GameMessage.Chaining, writer =>
        {
            WriteCard(writer, seat, card);
            writer.Write(seat);
            writer.Write((byte)card.Location);
            writer.Write((byte)card.Sequence);
            writer.Write(desc);
        });
    }

    private static GameBehavior StartPackets(string deckPath, bool first, params int[] known)
    {
        var client = new GameClient(new WindBotInfo
        {
            Chat = false, Deck = "Tachyon", DeckFile = deckPath, Dialog = "default"
        });
        var behavior = new GameBehavior(client);
        ai = (GameAI)typeof(GameBehavior).GetField("_ai", BindingFlags.NonPublic | BindingFlags.Instance)
            .GetValue(behavior);
        duel = ai.Duel;
        duel.Turn = 2;
        duel.Player = 1;
        duel.Phase = DuelPhase.Main1;
        duel.IsFirst = first;
        duel.IsNewRule = duel.IsNewRule2020 = true;
        SetupFields(known);
        ai.OnNewTurn();
        ai.OnNewPhase();
        return behavior;
    }

    // Real summon and chaining packets, then both normalized forms of 221
    // at GameAI. Use opposite wire seats without opening a socket.
    private static void RegainedPackets(string deckPath, int opening, bool droll, bool yesNo)
    {
        string label = "Opening " + opening + (droll ? " under Droll" : " with draws available")
            + (yesNo ? " 221 yes/no - " : " 221 chain - ");
        var behavior = StartPackets(deckPath, opening == 6, Regained, Magnamhut, Lubellion, Primal,
            opening == 6 ? Baldrake : Primal);
        var regained = bot.Hand[0];
        var mag = bot.Hand[1];
        var lubellion = bot.Hand[2];
        var primal = bot.Hand[3];
        Move(regained, CardLocation.SpellZone, 2);
        Move(mag, CardLocation.Grave);
        Move(lubellion, CardLocation.Grave);
        Move(primal, CardLocation.MonsterZone, 1);
        Move(bot.ExtraDeck.First(c => c.Id == (opening == 6 ? Neo : Tachyon)), CardLocation.MonsterZone);
        if (opening == 6)
        {
            Move(bot.ExtraDeck.First(c => c.Id == Draglubion), CardLocation.MonsterZone, 2);
            Move(bot.ExtraDeck.First(c => c.Id == Satellite), CardLocation.Grave);
        }
        else
        {
            var gift = bot.Hand.Single();
            duel.RemoveCard(CardLocation.Hand, gift, 0, gift.Sequence);
            duel.AddCard(CardLocation.MonsterZone, gift, 1, 1, (int)CardPosition.FaceUpAttack, Primal);
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Satellite));
            bot.MonsterZone[0].RawOverlays.Add(Satellite);
        }
        if (droll) ResolveDroll();
        var otherMag = Make(Magnamhut, CardLocation.MonsterZone, 1);
        duel.Fields[1].MonsterZone[0] = otherMag;
        duel.Fields[1].Graveyard.Add(Make(Lubellion, CardLocation.Grave, 1));
        byte own = (byte)(duel.IsFirst ? 0 : 1);
        byte other = (byte)(1 - own);
        Packet(behavior, GameMessage.SpSummoning, writer => WriteCard(writer, other, otherMag));
        Packet(behavior, GameMessage.SpSummoned);
        ChainPacket(behavior, other, otherMag, 0);
        Check(duel.LastSummonPlayer == -1 && duel.LastSummonedCards.Contains(otherMag)
            && duel.CurrentChainInfo.Single().ActivatePlayer == 1, label + "opposing trigger clears the summon player");
        bool accept = yesNo ? ai.OnSelectEffectYn(regained, -1)
            : ai.OnSelectChain(new[] { regained }, new[] { 0 }, new[] { false }, 0) == 0;
        Check(accept && !ai.HaveSelectedCards(), label + "accept Regained after the opposing trigger");
        ChainPacket(behavior, own, regained, Regained * 16 + 1);
        Check(ai.OnSelectCard(new[] { mag }, 1, 1, HintMsg.SpSummon, false).Single() == mag
            && !ai.HaveSelectedCards(), label + "target our own Magnamhut");
        Target(mag);
        Packet(behavior, GameMessage.ChainEnd);
        Check(ai.OnSelectChain(new[] { regained }, new[] { 0 }, new[] { false }, 0) == -1,
            label + "drop the now stale summon at chain end");
    }

    private static void RegainedChainControls()
    {
        Start(2, Regained, Magnamhut);
        duel.Player = 1;
        var regained = bot.Hand[0];
        var mag = bot.Hand[1];
        Move(regained, CardLocation.SpellZone);
        OpposingSummon();
        var cards = new[] { regained };
        var generic = new[] { 0 };
        var optional = new[] { false };
        Check(ai.OnSelectChain(cards, generic, optional, 0) == -1, "No timed revival without a Bystial");
        Move(mag, CardLocation.Grave);
        Check(ai.OnSelectChain(cards, generic, optional) == -1, "Idle zero is not a timed Regained trigger");
        Check(ai.OnSelectChain(cards, new[] { Regained * 16 }, optional, 0) == 0,
            "The explicit recycle remains available without Droll");
        while (bot.Deck.Count > 1)
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
        Check(ai.OnSelectChain(cards, generic, optional, 0) == -1
            && ai.OnSelectChain(cards, new[] { Regained * 16 + 1 }, optional, 0) == 0,
            "Avoid a last-card draw on an ambiguous offer but allow explicit revival");
        ResolveDroll();
        duel.LastSummonedCards.Clear();
        OpposingSummon();
        Check(ai.OnSelectChain(cards, generic, optional, 0) == 0,
            "Under Droll the low-deck trigger can only revive");
        foreach (int id in new[] { Neo, Tachyon, Draglubion, Harbinger, Dragluxion })
            Move(bot.ExtraDeck.First(c => c.Id == id), CardLocation.MonsterZone, bot.GetMonsterCount());
        Check(ai.OnSelectChain(cards, generic, optional, 0) == -1 && !ai.HaveSelectedCards(),
            "No timed revival into a full main monster zone");
    }

    private static void BaldrakeAfterXyz(string deckPath, bool laterSummon)
    {
        var behavior = StartPackets(deckPath, true, Baldrake, Primal, Druiswurm);
        var baldrake = bot.Hand[0];
        var primal = bot.Hand[1];
        var druis = bot.Hand[2];
        var tachyon = bot.ExtraDeck.First(c => c.Id == Tachyon);
        Move(baldrake, CardLocation.MonsterZone);
        Move(tachyon, CardLocation.MonsterZone, 1);
        Move(primal, CardLocation.MonsterZone, 2);
        Move(druis, CardLocation.MonsterZone, 3);
        var enemy = duel.Fields[1];
        ClientCard xyz;
        ClientCard mag;
        if (laterSummon)
        {
            // CL1 Magnamhut targets Veiler. CL2 Destruction revives a
            // properly summoned 107 first. Baldrake merges both summons.
            xyz = Make(Tachyon, CardLocation.Grave, 1);
            Set(xyz, "ProcCompleted", 0x0008);
            mag = Make(Magnamhut, CardLocation.Hand, 1);
            var veiler = Make(Veiler, CardLocation.Grave, 1);
            veiler.Sequence = 1;
            var destruction = Make(Destruction, CardLocation.SpellZone, 1);
            enemy.Hand.Add(mag);
            enemy.Graveyard.Add(xyz);
            enemy.Graveyard.Add(veiler);
            enemy.SpellZone[0] = destruction;
            ChainPacket(behavior, 1, mag, 0);
            Target(veiler);
            ChainPacket(behavior, 1, destruction, Destruction * 16 + 2);
            Target(xyz);
            duel.SolvingChainIndex = 2;
            duel.RemoveCard(CardLocation.Grave, xyz, 1, 0);
            duel.AddCard(CardLocation.MonsterZone, xyz, 1, 0, (int)CardPosition.FaceUpDefence, xyz.Id);
            Packet(behavior, GameMessage.SpSummoning, writer => WriteCard(writer, 1, xyz));
            Packet(behavior, GameMessage.SpSummoned);
            ai.OnChainSolved(2);
            duel.SolvingChainIndex = 1;
            duel.RemoveCard(CardLocation.Grave, veiler, 1, 0);
            duel.AddCard(CardLocation.Removed, veiler, 1, 0, (int)CardPosition.FaceUpAttack, veiler.Id);
            duel.RemoveCard(CardLocation.Hand, mag, 1, 0);
            duel.AddCard(CardLocation.MonsterZone, mag, 1, 1, (int)CardPosition.FaceUpAttack, mag.Id);
            Packet(behavior, GameMessage.SpSummoning, writer => WriteCard(writer, 1, mag));
            Packet(behavior, GameMessage.SpSummoned);
            EndLink();
            duel.RemoveCard(CardLocation.SpellZone, destruction, 1, 0);
            duel.AddCard(CardLocation.Grave, destruction, 1, 0, (int)CardPosition.FaceUpAttack, destruction.Id);
            ChainPacket(behavior, 1, mag, 0);
        }
        else
        {
            mag = Make(Magnamhut, CardLocation.MonsterZone, 1);
            mag.Sequence = 1;
            mag.IsSpecialSummoned = true;
            enemy.MonsterZone[1] = mag;
            xyz = Make(Dragluxion, CardLocation.MonsterZone, 1);
            enemy.MonsterZone[0] = xyz;
            Packet(behavior, GameMessage.SpSummoning, writer => WriteCard(writer, 1, xyz));
            Packet(behavior, GameMessage.SpSummoned);
            ChainPacket(behavior, 1, xyz, Dragluxion * 16);
        }
        var cards = new[] { baldrake };
        var generic = new[] { 0 };
        var optional = new[] { false };
        Check(ai.OnSelectChain(cards, generic, optional) == -1 && !ai.HaveSelectedCards(),
            "An untimed zero does not authorize an on-field Baldrake activation");
        Check(ai.OnSelectChain(cards, generic, optional, 0) == 0, laterSummon
            ? "Baldrake accepts the delayed Xyz trigger even when another summon was last"
            : "Baldrake accepts timed 221 after the opposing Dragluxion trigger");
        ChainPacket(behavior, 0, baldrake, Baldrake * 16 + 1);
        var costs = laterSummon ? new[] { druis, primal, tachyon } : new[] { tachyon, primal, druis };
        Check(ai.OnSelectCard(costs, 1, 1, HintMsg.Release, false).Single() == druis,
            "Tribute Druiswurm before Baldrake targets the Xyz");
        Move(druis, CardLocation.Grave);
        Target(xyz);
        duel.SolvingChainIndex = 2;
        if (laterSummon)
            duel.NegatedChainIndexList.Add(2);
        else
        {
            duel.RemoveCard(CardLocation.MonsterZone, xyz, 1, xyz.Sequence);
            duel.AddCard(CardLocation.Removed, xyz, 1, 0, (int)CardPosition.FaceUpAttack, xyz.Id);
            ai.OnMove(xyz, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Removed);
        }
        ai.OnChainSolved(2);
        EndLink();
        Check(ai.OnSelectEffectYn(druis, -1) && !ai.HaveSelectedCards(), laterSummon
            ? "Negating Baldrake does not undo the tribute or stop Druiswurm"
            : "Druiswurm can remove the other Special Summon on the next chain");
        ChainPacket(behavior, 0, druis, 0);
        var targets = laterSummon ? new[] { mag, xyz } : new[] { mag };
        var selected = ai.OnSelectCard(targets, 1, 1, HintMsg.ToGrave, false).Single();
        Check(targets.Contains(selected) && selected.Location == CardLocation.MonsterZone
            && selected.IsSpecialSummoned && !ai.HaveSelectedCards(),
            "Druiswurm selects a surviving opposing Special Summon");
        Target(selected);
        EndLink();

        Start(2, Baldrake, Druiswurm);
        duel.Player = 1;
        baldrake = bot.Hand[0];
        druis = bot.Hand[1];
        Move(baldrake, CardLocation.MonsterZone);
        Move(bot.ExtraDeck.First(c => c.Id == Tachyon), CardLocation.MonsterZone, 1);
        if (laterSummon)
        {
            Move(druis, CardLocation.MonsterZone, 2);
            Set(druis, "Attribute", (int)CardAttribute.Water);
        }
        Check(ai.OnSelectChain(new[] { baldrake }, generic, optional, 0) == -1 && !ai.HaveSelectedCards(),
            laterSummon ? "A WATER Druiswurm cannot pay Baldrake's LIGHT or DARK tribute"
                : "Keep the sole Tachyon Xyz when Baldrake has no spare tribute");
    }

    private static void NextSpiralXyz(ClientCard spiral, ClientCard mag, int boss, bool timedSearch = false)
    {
        duel.Turn++;
        duel.Player = 0;
        duel.Phase = DuelPhase.Main1;
        duel.LastSummonedCards.Clear();
        duel.LastSummonPlayer = -1;
        ai.OnNewTurn();
        ai.OnNewPhase();
        var menu = Menu();
        Activate(menu, spiral, Spiral * 16);
        Check(spiral.Location == CardLocation.Grave && ai.OnSelectIdleCmd(menu).Action == Action.Activate,
            "Summon Galactic Spiral Dragon from the GY on the next turn");
        Link(spiral, Spiral * 16, true);
        Summoned(spiral, 4);
        spiral.Position = (int)CardPosition.FaceUpDefence;
        EndLink();
        menu = Menu();
        Activate(menu, spiral, Spiral * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate,
            "Use Spiral's field effect before offering any Rank 8 summons");
        Link(spiral, Spiral * 16 + 1, true);
        foreach (var monster in bot.GetFaceupMonsters().Where(c => c.Level > 0))
            Set(monster, "Level", 8);
        EndLink();
        menu = Menu();
        OfferRanks(menu, Draglubion, Harbinger, Dragluxion);
        var action = ai.OnSelectIdleCmd(menu);
        var rank = bot.ExtraDeck.First(c => c.Id == boss);
        Check(action.Action == Action.SpSummon && menu.SpecialSummonableCards[action.Index] == rank,
            "Choose " + rank.Name + " for the new pair");
        var bodies = bot.GetFaceupMonsters().Where(c => c.Level == 8).Reverse().ToList();
        var materials = ai.OnSelectCard(bodies, 2, 2, HintMsg.XyzMaterial, false);
        Check(materials.Count == 2 && materials.Contains(mag) && materials.Contains(spiral),
            "Use Spiral and Magnamhut as materials, keeping any fielded Druiswurm");
        ai.CleanSelectMaterials();
        foreach (var material in materials)
        {
            duel.RemoveCard(CardLocation.MonsterZone, material, 0, material.Sequence);
            material.Location = CardLocation.Overlay;
            rank.RawOverlays.Add(material.RawId);
        }
        Summoned(rank, 1);
        if (boss != Dragluxion) return;
        rank.LastLocation = CardLocation.Extra;
        bool search = timedSearch
            ? ai.OnSelectChain(new[] { rank }, new[] { 0 }, new[] { false }, 0) == 0
            : ai.OnSelectEffectYn(rank, Dragluxion * 16);
        Check(search && !ai.HaveSelectedCards(), timedSearch
            ? "The restored Dragluxion accepts the timed 221 search after Droll expires"
            : "The restored Dragluxion accepts the explicit search after Droll expires");
        Link(rank, timedSearch ? 0 : Dragluxion * 16, true);
        var choices = timedSearch ? new[] { Counter, Primal } : new[] { Primal, Counter };
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, choices) == Primal,
            "Find Primal to continue the recovered Xyz line");
        bot.Hand.Add(Make(Primal, CardLocation.Hand));
        EndLink();
        menu = Menu();
        Activate(menu, rank, Dragluxion * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate,
            "Use the two materials for Dragluxion's overlay effect");
        Link(rank, Dragluxion * 16 + 1, false);
        rank.RawOverlays.Clear();
        foreach (var material in materials)
            Move(material, CardLocation.Grave);
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Harbinger, Tachyon, Draglubion) == Tachyon,
            "Overlay into 107 after paying both materials");
        EndLink();
    }

    private static void DruiswurmOrSpiral(bool reverse, bool target = true, bool monster = true,
        int room = 3, bool spent = false)
    {
        Start(4, Magnamhut, Spiral, Druiswurm, Baldrake);
        duel.Player = 1;
        var mag = bot.Hand[0];
        var spiral = bot.Hand[1];
        var druis = bot.Hand[2];
        var veiler = Make(Veiler, CardLocation.Grave, 1);
        if (target) duel.Fields[1].Graveyard.Add(veiler);
        if (monster)
        {
            OpposingSummon();
            // A defender precludes the faster Draglubion / Numeron lethal.
            duel.Fields[1].MonsterZone[0].Position = (int)CardPosition.FaceUpDefence;
        }
        if (spent)
        {
            Link(druis, 0, false);
            Target(veiler);
            EndLink(true);
        }
        Move(bot.Hand[3], CardLocation.Removed);
        Move(spiral, CardLocation.Grave);
        Move(druis, CardLocation.Grave);
        Move(bot.ExtraDeck.First(c => c.Id == Tachyon), CardLocation.MonsterZone);
        ResolveDroll();
        Summoned(mag, 1);
        foreach (int id in new[] { Neo, Draglubion, Harbinger }.Take(3 - room))
            Move(bot.ExtraDeck.First(c => c.Id == id), CardLocation.MonsterZone, bot.GetMonsterCount());
        Check(ai.OnSelectEffectYn(mag, -1), "Register Magnamhut with Druiswurm and Spiral in the GY");
        Link(mag, 0, true);
        EndLink();
        duel.Phase = DuelPhase.End;
        ai.OnNewPhase();
        bool live = target && monster && room >= 2 && !spent;
        var offers = reverse ? new[] { druis, spiral } : new[] { spiral, druis };
        var chosen = ai.OnSelectCard(offers, 1, 1, HintMsg.AddToHand, false).Single();
        Check(chosen == (live ? druis : spiral), live
            ? "Recover live Druiswurm and leave Spiral usable from the GY" + (reverse ? " in reverse order" : "")
            : "Keep Spiral with " + (!target ? "no opposing target" : !monster ? "no opposing monster"
                : room < 2 ? "fewer than two free zones" : "Druiswurm's hand effect spent"));
        if (!live) return;
        Move(druis, CardLocation.Hand);
        Check(ai.OnSelectChain(new[] { druis }, new[] { 0 }, new[] { false }, 0) == 0,
            "Activate the recovered Druiswurm before leaving the opposing End Phase");
        Link(druis, 0, false);
        Check(ai.OnSelectCard(new[] { spiral, veiler }, 1, 1, HintMsg.Remove, false).Single() == veiler,
            "Druiswurm banishes the public opposing Veiler and preserves Spiral");
        Target(veiler);
        duel.SolvingChainIndex = 1;
        duel.RemoveCard(CardLocation.Grave, veiler, 1, veiler.Sequence);
        duel.AddCard(CardLocation.Removed, veiler, 1, 0, (int)CardPosition.FaceUpAttack, veiler.Id);
        ai.OnMove(veiler, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
        Summoned(druis, 3);
        EndLink();
        NextSpiralXyz(spiral, mag, Harbinger);
    }

    private static void DruiswurmBanishLocks()
    {
        const int IronWall = 30459350, Lancea = 34267821, ChaosHunter = 97940434, Kycoo = 88240808;
        foreach (int id in new[] { IronWall, ChaosHunter, Kycoo, Lancea })
        foreach (int side in new[] { 1, 0 })
        foreach (string state in new[] { "active", "disabled", "set" })
        {
            // Lancea can only be tributed by the non-turn player.
            if (id == Lancea && (side == 1 || state == "set")) continue;
            Start(6, Magnamhut, Spiral, Druiswurm);
            duel.Player = 1;
            var mag = bot.Hand[0];
            var spiral = bot.Hand[1];
            var druis = bot.Hand[2];
            Move(spiral, CardLocation.Grave);
            Move(druis, CardLocation.Grave);
            var drag = bot.ExtraDeck.First(c => c.Id == Dragluxion);
            if (side == 1)
            {
                Move(drag, CardLocation.Grave);
                foreach (var copy in bot.ExtraDeck.Where(c => c.Id == Dragluxion).ToArray())
                    Move(copy, CardLocation.Removed);
            }
            Move(bot.ExtraDeck.First(c => c.Id == Harbinger), CardLocation.MonsterZone);
            OpposingSummon();
            duel.Fields[1].Graveyard.Add(Make(Veiler, CardLocation.Grave, 1));
            ResolveDroll();
            Summoned(mag, 1);
            Check(ai.OnSelectEffectYn(mag, -1), "Register Magnamhut before the banish restriction");
            Link(mag, 0, true);
            EndLink();

            // Simulate a changed board after registration. The restriction
            // can be on either side without changing the registered list.
            var zone = id == IronWall ? CardLocation.SpellZone : CardLocation.MonsterZone;
            var blocker = Make(state == "set" && side == 1 ? 0 : id, zone, side);
            blocker.Sequence = 3;
            if (id == IronWall) duel.Fields[side].SpellZone[3] = blocker;
            else duel.Fields[side].MonsterZone[3] = blocker;
            if (id == Lancea)
            {
                Link(blocker, Lancea * 16 + 1, false);
                Move(blocker, CardLocation.Grave);
                EndLink(state == "disabled");
            }
            else if (state == "disabled") Set(blocker, "Disabled", 1);
            else if (state == "set") blocker.Position = (int)CardPosition.FaceDownDefence;

            duel.Phase = DuelPhase.End;
            ai.OnNewPhase();
            var offers = side == 1 ? new[] { druis, spiral, drag } : new[] { spiral, druis };
            bool blocked = state == "active" && (side == 1 || id == IronWall || id == Lancea);
            var expected = !blocked ? druis : side == 1 ? drag : spiral;
            var pick = ai.OnSelectCard(offers, 1, 1, HintMsg.AddToHand, false).Single();
            Check(pick == expected && !ai.HaveSelectedCards(), "Recover " + expected.Name
                + " with " + state + " banish restriction " + id + " on side " + side);
        }
    }

    private enum SpiralBoard
    {
        Spent, Spare, Unknown, TachyonReady, LoneDragon, Full, LiveDruiswurm, StrandedDruiswurm
    }

    private static void DragluxionOrSpiral(SpiralBoard board, bool reverse = false)
    {
        Start(4, Magnamhut, Spiral, Druiswurm);
        duel.Player = 1;
        var mag = bot.Hand[0];
        var spiral = bot.Hand[1];
        var druis = bot.Hand[2];
        var drag = bot.ExtraDeck.First(c => c.Id == Dragluxion);
        Move(spiral, CardLocation.Grave);
        Move(drag, CardLocation.Grave);
        if (board != SpiralBoard.Spare)
        {
            foreach (var copy in bot.ExtraDeck.Where(c => c.Id == Dragluxion).ToArray())
                Move(copy, CardLocation.Removed);
        }
        if (board == SpiralBoard.Unknown) bot.ExtraDeck.First(c => c.Id == Sentry).SetId(0);
        if (board != SpiralBoard.LoneDragon)
        {
            int partner = board == SpiralBoard.TachyonReady ? Tachyon : Draglubion;
            Move(bot.ExtraDeck.First(c => c.Id == partner), CardLocation.MonsterZone);
        }
        if (board == SpiralBoard.LiveDruiswurm || board == SpiralBoard.StrandedDruiswurm)
            Move(druis, CardLocation.Grave);
        else
            Move(druis, CardLocation.Removed);
        OpposingSummon();
        if (board == SpiralBoard.LiveDruiswurm) duel.Fields[1].Graveyard.Add(Make(Veiler, CardLocation.Grave, 1));
        ResolveDroll();
        Summoned(mag, 1);
        if (board == SpiralBoard.Full)
        {
            foreach (int id in new[] { Harbinger, Harbinger, Numeron })
                Move(bot.ExtraDeck.First(c => c.Id == id), CardLocation.MonsterZone, bot.GetMonsterCount());
        }
        Check(ai.OnSelectEffectYn(mag, -1), "Register the delayed recovery before comparing Spiral and Dragluxion");
        Link(mag, 0, true);
        EndLink();
        duel.Phase = DuelPhase.End;
        ai.OnNewPhase();
        var offered = bot.Graveyard.ToList();
        if (reverse) offered.Reverse();
        var expected = board == SpiralBoard.LiveDruiswurm ? druis
            : board == SpiralBoard.Spent || board == SpiralBoard.StrandedDruiswurm ? drag : spiral;
        var chosen = ai.OnSelectCard(offered, 1, 1, HintMsg.AddToHand, false).Single();
        Check(chosen == expected && !ai.HaveSelectedCards(), "Recover " + expected.Name + " under Droll ("
            + board + (reverse ? ", reversed)" : ")"));
        if (chosen != drag) return;
        Move(drag, CardLocation.Extra, bot.ExtraDeck.Count);
        drag.Position = (int)CardPosition.FaceDownDefence;
        NextSpiralXyz(spiral, mag, Dragluxion, timedSearch: reverse);
    }

    private static void DragluxionPromptControls(bool negated)
    {
        Start(3, Infinity, Spiral);
        ResolveDroll(negated);
        var rank = bot.ExtraDeck.First(c => c.Id == Dragluxion);
        rank.RawOverlays.AddRange(bot.Hand.Select(c => c.RawId));
        bot.Hand.Clear();
        Summoned(rank, 0);
        rank.LastLocation = CardLocation.Extra;
        var cards = new[] { rank };
        var generic = new[] { 0 };
        var optional = new[] { false };
        Check(ai.OnSelectChain(cards, generic, optional) == -1 && !ai.HaveSelectedCards(),
            "An untimed zero cannot start a Dragluxion search or overlay");
        Check(ai.OnSelectChain(cards, generic, optional, 0) == (negated ? 0 : -1)
            && ai.OnSelectEffectYn(rank, -1) == negated && rank.OverlayCount == 2, negated
            ? "A negated Droll allows either generic search prompt without a detach"
            : "Resolved Droll blocks both generic search prompts without a detach");
        Set(rank, "Disabled", 1);
        Check(ai.OnSelectChain(cards, generic, optional, 0) == -1,
            "A disabled Dragluxion declines the timed trigger");
        Set(rank, "Disabled", 0);
        if (negated)
        {
            rank.LastLocation = CardLocation.Grave;
            Check(ai.OnSelectChain(cards, generic, optional, 0) == -1,
                "A graveyard revival cannot trigger the Extra Deck search");
            rank.LastLocation = CardLocation.Extra;
            Link(rank, 0, true);
            EndLink(true);
            Check(ai.OnSelectChain(cards, generic, optional, 0) == -1,
                "Negating the search does not restore its use this turn");
        }
        var menu = Menu();
        Activate(menu, rank, Dragluxion * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate && !ai.HaveSelectedCards(),
            "The separate two-material ignition stays available after the search window");
    }

    private static void MagnamhutAfterDroll()
    {
        // Droll stops Deck adds. Magnamhut can still take a Dragon from our
        // graveyard when the delayed operation runs (c33854624.lua, thop).
        foreach (bool reverse in new[] { false, true })
        {
            Start(2, Magnamhut, Lubellion, Seyfert);
            duel.Player = 1;
            ResolveDroll();
            Move(bot.ExtraDeck.First(c => c.Id == Tachyon), CardLocation.MonsterZone);
            var mag = bot.Hand[0];
            var lubellion = bot.Hand[1];
            var seyfert = bot.Hand[2];
            Move(lubellion, CardLocation.Grave);
            if (reverse) Set(lubellion, "Race", 0);
            Move(mag, CardLocation.MonsterZone, 1);
            Check(ai.OnSelectEffectYn(mag, -1) && !ai.HaveSelectedCards(),
                "Under Droll register Magnamhut with only Lubellion in the GY"
                + (reverse ? " before a race update" : ""));
            Link(mag, 0, true);
            EndLink();
            Move(seyfert, CardLocation.Grave);
            duel.Phase = DuelPhase.End;
            ai.OnNewPhase();
            var offered = reverse ? new[] { seyfert, lubellion } : new[] { lubellion, seyfert };
            Check(ai.OnSelectCard(offered, 1, 1, HintMsg.AddToHand, false).Single() == seyfert,
                "Re-evaluate the offered GY Dragons at End Phase" + (reverse ? " in reverse order" : ""));
            Check(ai.Executor.OnSelectCard(offered, 1, 1, HintMsg.AddToHand, false) == null,
                "Only one delayed GY selection belongs to Magnamhut");
        }

        foreach (bool negated in new[] { false, true })
        {
            Start(2, Magnamhut, Veiler);
            duel.Player = 1;
            ResolveDroll(negated);
            var mag = bot.Hand[0];
            Move(bot.Hand[1], CardLocation.Grave);
            Move(bot.ExtraDeck.First(c => c.Id == Satellite), CardLocation.Grave);
            Move(bot.ExtraDeck.First(c => c.Id == Dragluxion), CardLocation.Grave);
            duel.Fields[1].Graveyard.Add(Make(Cloud, CardLocation.Grave, 1));
            Move(mag, CardLocation.MonsterZone);
            Check(ai.OnSelectEffectYn(mag, -1) == negated && !ai.HaveSelectedCards(), negated
                ? "A negated Droll leaves Magnamhut's Deck search available"
                : "No Dragon can reach our hand, so keep Satellite and leave spare Extra Deck copies alone");
            if (negated) continue;
            Move(mag, CardLocation.Grave);
            duel.Turn++;
            duel.Player = 0;
            ai.OnNewTurn();
            ai.OnNewPhase();
            Move(mag, CardLocation.MonsterZone);
            Check(ai.OnSelectEffectYn(mag, -1), "Magnamhut can search the Deck after Droll expires");
        }
    }

    private static void SelectLubellion(ClientCard baldrake, ClientCard lubellion, bool reverse, string label)
    {
        Link(baldrake, 0, false);
        var offered = bot.Graveyard.Where(c => c.IsMonster()).ToList();
        if (reverse) offered.Reverse();
        Check(ai.OnSelectCard(offered, 1, 1, HintMsg.Remove, false).Single() == lubellion
            && !ai.HaveSelectedCards(), label + "Baldrake targets Lubellion");
        Target(lubellion);
    }

    private static void Summoned(ClientCard card, int slot)
    {
        Move(card, CardLocation.MonsterZone, slot);
        card.IsSpecialSummoned = true;
        duel.LastSummonedCards.Clear();
        duel.LastSummonedCards.Add(card);
        duel.LastSummonPlayer = 0;
        ai.OnSpSummoned();
    }

    // Follow-up snapshots for openings.json entries 6 and 7. Seven normally
    // finds the second Primal at End Phase. Only play a hand Bystial there
    // when it is already known, never predict the Regained draw.
    private static void SeyfertFollowUp(int opening, int zones, bool protect, bool haveBaldrake = true)
    {
        bool neo = opening == 6;
        string label = "Opening " + opening + (!neo && haveBaldrake ? " (later Baldrake stress case)" : "")
            + ", free zones " + zones
            + (!haveBaldrake ? ", no Baldrake - " : protect ? ", live counter - " : ", spent counters - ");
        var known = new List<int> { Regained, Magnamhut, Lubellion, Primal, Destruction, Counter, Counter };
        if (haveBaldrake) known.Add(Baldrake);
        if (!neo) known.Add(Primal);
        Start(2, known.ToArray());
        duel.Player = 1;
        var regained = bot.Hand[0];
        var mag = bot.Hand[1];
        var lubellion = bot.Hand[2];
        var primal = bot.Hand[3];
        var destruction = bot.Hand[4];
        var counter = bot.Hand[5];
        var baldrake = bot.Hand.SingleOrDefault(c => c.Id == Baldrake);
        Move(regained, CardLocation.SpellZone);
        if (protect)
        {
            Move(destruction, CardLocation.SpellZone, 1);
            destruction.Position = (int)CardPosition.FaceDownDefence;
            if (neo)
            {
                Move(counter, CardLocation.SpellZone, 2);
                counter.Position = (int)CardPosition.FaceDownDefence;
            }
        }
        else
        {
            // Both counters and Destruction's recovery have already been spent.
            Move(destruction, CardLocation.Grave);
            Move(counter, CardLocation.Grave);
            Move(bot.Hand.Single(c => c.Id == Counter), CardLocation.Grave);
        }
        Move(mag, CardLocation.Grave);
        Move(lubellion, CardLocation.Grave);
        Move(primal, CardLocation.MonsterZone, 1);
        Move(bot.ExtraDeck.First(c => c.Id == (neo ? Neo : Tachyon)), CardLocation.MonsterZone);
        if (neo)
        {
            Move(bot.ExtraDeck.First(c => c.Id == Draglubion), CardLocation.MonsterZone, 2);
            Move(bot.ExtraDeck.First(c => c.Id == Satellite), CardLocation.Grave);
        }
        else
        {
            var gift = bot.Hand.Single(c => c.Id == Primal);
            duel.RemoveCard(CardLocation.Hand, gift, 0, gift.Sequence);
            duel.AddCard(CardLocation.MonsterZone, gift, 1, 1, (int)CardPosition.FaceUpAttack, Primal);
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Satellite));
            bot.MonsterZone[0].RawOverlays.Add(Satellite);
        }
        // Extra bodies constrain the main zones only in the stress cases.
        if (!neo && zones < 3) Move(bot.ExtraDeck.First(c => c.Id == Draglubion), CardLocation.MonsterZone, 2);
        if (zones == 1) Move(bot.ExtraDeck.First(c => c.Id == Harbinger), CardLocation.MonsterZone, 3);

        // Assume an earlier Main Phase recycle drew a card, enabling Droll.
        // The Draw Phase Primal search alone does not give that window.
        ResolveDroll();
        OpposingSummon();
        Check(ai.OnSelectEffectYn(regained, -1), label + "revive under Droll");
        Link(regained, Regained * 16 + 1, false);
        duel.LastSummonPlayer = -1;
        Check(ai.OnSelectCard(new[] { mag }, 1, 1, HintMsg.SpSummon, false).Single() == mag,
            label + "Regained targets Magnamhut");
        Target(mag);
        if (haveBaldrake)
        {
            Check(OfferBaldrake() == (zones == 1 ? -1 : 0) && !ai.HaveSelectedCards(),
                label + (zones == 1 ? "reserve the last zone" : "chain Baldrake"));
            if (zones > 1) SelectLubellion(baldrake, lubellion, !neo, label);
            var called = Make(Called, CardLocation.SpellZone, 1);
            duel.Fields[1].SpellZone[0] = called;
            Link(called, 0, false);
            Target(mag);
            int removal = duel.CurrentChain.Count;
            if (protect)
            {
                Check(ai.OnSelectChain(new[] { counter }, new[] { 0 }, new[] { false }) == 0,
                    label + (neo ? "use set Transmigration against Called" : "use Transmigration from hand against Called"));
                if (!neo) Move(counter, CardLocation.SpellZone, 2);
                counter.Position = (int)CardPosition.FaceUpAttack;
                Link(counter, 0, true);
                duel.SolvingChainIndex = removal + 1;
                duel.NegatedChainIndexList.Add(removal);
                ai.OnChainSolved(removal + 1);
            }
            duel.SolvingChainIndex = removal;
            if (!protect) Move(mag, CardLocation.Removed);
            ai.OnChainSolved(removal);
            duel.Fields[1].SpellZone[0] = null;
            if (zones > 1)
            {
                duel.SolvingChainIndex = 2;
                Move(lubellion, CardLocation.Removed);
                Summoned(baldrake, 4);
                ai.OnChainSolved(2);
            }
        }
        duel.SolvingChainIndex = 1;
        if (mag.Location == CardLocation.Grave) Summoned(mag, haveBaldrake && zones > 1 ? 3 : 4);
        EndLink();
        if (protect && haveBaldrake) Move(counter, CardLocation.Grave);
        if (!haveBaldrake || protect)
        {
            Check(ai.OnSelectEffectYn(mag, -1) == (!haveBaldrake || zones == 1),
                label + "recover a Dragon to hand under Droll or keep Satellite for battle");
            return;
        }
        if (zones == 1)
        {
            Check(OfferBaldrake() == 0, label + "Called freed the reservation for a fresh chain");
            SelectLubellion(baldrake, lubellion, !neo, label);
            duel.SolvingChainIndex = 1;
            Move(lubellion, CardLocation.Removed);
            Summoned(baldrake, 4);
            EndLink();
        }
        // The failed revival has been used. Only Baldrake gets a prompt on
        // the next opposing Xyz summon and pays before targeting that Xyz.
        var threat = Make(Tachyon, CardLocation.MonsterZone, 1);
        threat.Sequence = 2;
        threat.IsSpecialSummoned = true;
        duel.Fields[1].MonsterZone[2] = threat;
        duel.LastSummonedCards.Clear();
        duel.LastSummonedCards.Add(threat);
        duel.LastSummonPlayer = 1;
        ai.OnSpSummoned();
        Check(mag.Location == CardLocation.Removed && lubellion.Location == CardLocation.Removed
            && bot.MonsterZone[4] == baldrake && ai.OnSelectEffectYn(baldrake, Baldrake * 16 + 1),
            label + "Baldrake answers the next Xyz despite losing Magnamhut");
        Link(baldrake, Baldrake * 16 + 1, false);
        var costs = bot.GetFaceupMonsters().Where(c => c != baldrake).ToList();
        Check(ai.OnSelectCard(costs, 1, 1, HintMsg.Release, false).Single() == primal
            && !ai.HaveSelectedCards(), label + "release Primal and preserve the Tachyon Xyz");
        Move(primal, CardLocation.Grave);
        Target(threat);
        bool negated = zones == 1;
        if (!negated)
        {
            duel.SolvingChainIndex = 1;
            duel.RemoveCard(CardLocation.MonsterZone, threat, 1, threat.Sequence);
            duel.AddCard(CardLocation.Removed, threat, 1, 0, (int)CardPosition.FaceUpAttack, threat.Id);
            ai.OnMove(threat, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Removed);
        }
        EndLink(negated);
        Check(primal.Location == CardLocation.Grave && !ai.HaveSelectedCards()
            && threat.Location == (negated ? CardLocation.MonsterZone : CardLocation.Removed),
            label + (negated ? "a negated removal still spends the tribute" : "the tribute stays spent after removal"));
    }

    private static void MagnamhutRecoveryOrder(int expected, params int[] extra)
    {
        foreach (bool reverse in new[] { false, true })
        {
            Start(2, new[] { Magnamhut, Spiral, Lubellion }.Concat(extra).ToArray());
            duel.Player = 1;
            var mag = bot.Hand[0];
            var spiral = bot.Hand[1];
            var lubellion = bot.Hand[2];
            Move(spiral, CardLocation.Grave);
            Move(lubellion, CardLocation.Grave);
            if (extra.Contains(Primal)) Move(bot.Hand.Single(c => c.Id == Primal), CardLocation.Grave);
            Move(bot.ExtraDeck.First(c => c.Id == Tachyon), CardLocation.MonsterZone);
            ResolveDroll();
            Summoned(mag, 1);
            Check(ai.OnSelectEffectYn(mag, -1), "Register a graveyard-only recovery beside 107");
            Link(mag, 0, true);
            EndLink();
            duel.Phase = DuelPhase.End;
            ai.OnNewPhase();
            var offered = bot.Graveyard.ToList();
            if (reverse) offered.Reverse();
            var selected = ai.OnSelectCard(offered, 1, 1, HintMsg.AddToHand, false).Single();
            string reason = expected == Primal ? "keep Primal first with Tachyon ready"
                : expected == Lubellion ? "recover Lubellion and leave Spiral usable from the GY"
                : extra.Contains(Lubellion) ? "avoid a duplicate Lubellion" : "avoid Lubellion with no Bystials left to search";
            Check(selected == offered.Single(c => c.Id == expected) && !ai.HaveSelectedCards(),
                "Under Droll " + reason + (reverse ? " in reverse order" : ""));
            if (expected != Lubellion) continue;

            Move(selected, CardLocation.Hand);
            duel.Turn++;
            duel.Player = 0;
            duel.Phase = DuelPhase.Main1;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var menu = Menu();
            Activate(menu, lubellion, 0);
            Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate && spiral.Location == CardLocation.Grave,
                "The recovered Lubellion can search on the next turn");
            Link(lubellion, 0, false);
            Move(lubellion, CardLocation.Grave);
            duel.SolvingChainIndex = 1;
            Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Baldrake, Druiswurm) == Druiswurm,
                "Pay the recovered Lubellion to find Druiswurm");
            EndLink();
        }
    }

    private static void MagnamhutKeepsSatellite(int dragon = 0, bool exhausted = false)
    {
        // Opening six's actual End Phase offer under Droll was Satellite,
        // Lubellion. An Extra Deck Dragon would go back there, not to hand.
        if (dragon == 0)
        {
            Start(2, Magnamhut);
            duel.Player = 1;
            Move(bot.ExtraDeck.First(c => c.Id == Neo), CardLocation.MonsterZone);
            Move(bot.ExtraDeck.First(c => c.Id == Satellite), CardLocation.Grave);
            ResolveDroll();
            Summoned(bot.Hand.Single(), 1);
            Check(!ai.OnSelectEffectYn(bot.MonsterZone[1], -1),
                "Keep a lone Satellite in the GY to boost Neo in battle");
            return;
        }
        foreach (bool reverse in new[] { false, true })
        {
            bool opening = dragon == Lubellion && !exhausted;
            var known = new List<int> { Magnamhut, dragon };
            if (opening) known.Add(Primal);
            if (exhausted) known.AddRange(new[] { Baldrake, Druiswurm });
            Start(1, known.ToArray());
            var mag = bot.Hand[0];
            var recover = bot.Hand[1];
            Move(recover, CardLocation.Grave);
            ResolveDroll();
            Summoned(mag, 0);
            Check(ai.OnSelectEffectYn(mag, -1), "Register recovery with " + recover.Name + " in the GY");
            Link(mag, 0, true);
            EndLink();
            Move(mag, CardLocation.Grave);
            Move(bot.ExtraDeck.First(c => c.Id == Neo), CardLocation.MonsterZone);
            Move(bot.ExtraDeck.First(c => c.Id == Draglubion), CardLocation.MonsterZone, 1);
            var satellite = bot.ExtraDeck.First(c => c.Id == Satellite);
            Move(satellite, CardLocation.Grave);
            duel.Phase = DuelPhase.End;
            ai.OnNewPhase();
            var offered = reverse ? new[] { recover, satellite } : new[] { satellite, recover };
            Check(ai.OnSelectCard(offered, 1, 1, HintMsg.AddToHand, false).Single() == recover
                && !ai.HaveSelectedCards(), (opening ? "Opening 6 - " : "") + "keep Satellite for battle and take "
                + recover.Name + (exhausted ? " even without a search target" : "") + (reverse ? " in reverse order" : ""));
        }
    }

    private static void MagnamhutExtraRecovery(bool exhausted, bool loseHandTarget, bool unknownSlot = false)
    {
        Start(4, loseHandTarget ? new[] { Magnamhut, Lubellion } : new[] { Magnamhut });
        duel.Player = 1;
        var mag = bot.Hand[0];
        var satellite = bot.ExtraDeck.First(c => c.Id == Satellite);
        var dragluxion = bot.ExtraDeck.First(c => c.Id == Dragluxion);
        Move(bot.ExtraDeck.First(c => c.Id == Neo), CardLocation.MonsterZone);
        Move(satellite, CardLocation.Grave);
        Move(dragluxion, CardLocation.Grave);
        if (exhausted)
        {
            foreach (var copy in bot.ExtraDeck.Where(c => c.Id == Dragluxion).ToArray())
                Move(copy, CardLocation.Removed);
        }
        if (unknownSlot) bot.ExtraDeck.First(c => c.Id == Harbinger).SetId(0);
        if (loseHandTarget) Move(bot.Hand[1], CardLocation.Grave);
        ResolveDroll();
        Summoned(mag, 1);
        bool activate = loseHandTarget || exhausted && !unknownSlot;
        Check(ai.OnSelectEffectYn(mag, -1) == activate, loseHandTarget
            ? "Register Magnamhut while Lubellion is recoverable"
            : unknownSlot ? "Do not infer Dragluxion is exhausted when an Extra Deck slot is unknown"
            : exhausted ? "Restore Dragluxion under Droll when none remain in the Extra Deck"
            : "Decline an optional recycle when another Dragluxion is still available");
        if (!activate) return;
        Link(mag, 0, true);
        EndLink();
        if (loseHandTarget) Move(bot.Graveyard.Single(c => c.Id == Lubellion), CardLocation.Removed);
        duel.Phase = DuelPhase.End;
        ai.OnNewPhase();
        var offered = loseHandTarget ? new[] { satellite, dragluxion } : new[] { dragluxion, satellite };
        Check(ai.OnSelectCard(offered, 1, 1, HintMsg.AddToHand, false).Single() == dragluxion
            && !ai.HaveSelectedCards(), loseHandTarget
            ? "When Lubellion leaves, finish the mandatory recycle without losing Satellite"
            : "Recycle the exhausted Dragluxion and leave Satellite for battle");
    }

    private static void SeventhPayment(int[] opening, bool planned, bool reverse, params int[] allowed)
    {
        // Account for the three known recruits before offering Seventh.
        Start(1, opening.Concat(new[] { Cloud, Primal, Seventh }).ToArray());
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        Move(bot.Hand.First(c => c.Id == Seyfert), CardLocation.Grave);
        Move(bot.Hand.First(c => c.Id == Cloud), CardLocation.Grave);
        var primal = bot.Hand.First(c => c.Id == Primal);
        Move(primal, CardLocation.MonsterZone);
        Link(primal, Primal * 16 + 1, true);
        EndLink();
        var seventh = bot.Hand.First(c => c.Id == Seventh);
        if (planned)
        {
            var menu = Menu();
            Activate(menu, seventh, 0);
            Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Take Seventh with Primal on the field");
        }
        Move(seventh, CardLocation.SpellZone);
        if (planned)
            Check(Pick(HintMsg.Confirm, CardLocation.Extra, Sentry, Tachyon) == Tachyon,
                "Reveal 107 for the Seyfert opening before the link");
        Link(seventh, 0, true);
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Primal, Spiral, Lubellion, Infinity) == Lubellion,
            "Seventh searches the second level eight");
        bot.Hand.Add(Make(Lubellion, CardLocation.Hand));
        var offered = bot.Hand.ToList();
        if (reverse) offered.Reverse();
        var returned = ai.OnSelectCard(offered, 1, 1, HintMsg.ToDeck, false).Single();
        Check(offered.Contains(returned) && !ai.HaveSelectedCards() && allowed.Contains(returned.Id),
            (allowed.Contains(Destruction) ? "Return Destruction before Called, Magnamhut or Transmigration"
                : "Keep Destruction, Called and the searched Lubellion for the Neo line")
            + (planned ? " with the idle plan" : " without a plan") + (reverse ? " in reverse order" : ""));
        EndLink();
    }

    private static void SeventhReturn()
    {
        int[] opening = { Seyfert, Destruction, Ash, Veiler, Called };
        SeventhPayment(new[] { Seyfert, Destruction, Called, Magnamhut, Counter }, true, false, Destruction);
        SeventhPayment(opening, true, false, Ash, Veiler);
        SeventhPayment(opening, false, false, Ash, Veiler);
        SeventhPayment(opening, false, true, Ash, Veiler);
    }

    private static void SeventhInterruption()
    {
        Start(1, Seventh, Seventh, Destruction, Counter, Called);
        var first = bot.Hand[0];
        var menu = Menu();
        Activate(menu, first, 0);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Open Seventh before Ash");
        Move(first, CardLocation.SpellZone);
        Check(Pick(HintMsg.Confirm, CardLocation.Extra, Sentry, Tachyon) == Tachyon, "Reveal 107 before Ash");
        Link(first, 0, false);
        var ash = Make(Ash, CardLocation.Grave, 1);
        duel.Fields[1].Graveyard.Add(ash);
        Link(ash, 0, false);
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(1);
        ai.OnChainSolved(2);
        EndLink();
        Move(first, CardLocation.Grave);
        Check(!ai.OnSelectEffectYn(bot.Hand[0], 0) && !ai.HaveSelectedCards(),
            "Ash leaves no Seventh return and no second activation this turn");
        duel.Turn = 3;
        ai.OnNewTurn();
        ai.OnNewPhase();
        Check(ai.OnSelectEffectYn(bot.Hand[0], 0), "The remaining Seventh is live next turn");
    }

    private static void InterruptedMenu()
    {
        OpenCompetition();
        MainPhaseAction action = Compete();
        Check(action.Action == Action.Activate && action.Index == 1 && !ai.HaveSelectedCards(),
            "Choose Infinity over both a normal Seyfert and Seventh without queuing a search");

        Start(1, Infinity, Seventh, Ash, Counter, 97268402);
        MainPhase menu = Menu();
        ClientCard infinity = bot.Hand.First(c => c.Id == Infinity);
        ClientCard seventh = bot.Hand.First(c => c.Id == Seventh);
        Activate(menu, seventh, 0);
        Activate(menu, infinity, Infinity * 16);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.Activate && action.Index == 1, "Lead with Infinity when Seventh is the backup");
        Link(infinity, Infinity * 16, false);
        var ash = Make(Ash, CardLocation.Grave, 1);
        duel.Fields[1].Graveyard.Add(ash);
        Link(ash, 0, false);
        duel.NegatedChainIndexList.Add(1);
        duel.SolvingChainIndex = 2;
        ai.OnChainSolved(2);
        EndLink();
        menu = Menu();
        Activate(menu, seventh, 0);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.Activate && action.Index == 0 && !ai.HaveSelectedCards(),
            "An Ash-negated Infinity changes the next live menu to Seventh");
        bot.Hand.Remove(seventh);
        duel.AddCard(CardLocation.SpellZone, seventh, 0, 0, (int)CardPosition.FaceUpAttack, Seventh);
        ai.OnMove(seventh, 0, (int)CardLocation.Hand, 0, (int)CardLocation.SpellZone);
        Check(Pick(HintMsg.Confirm, CardLocation.Extra, Tachyon, Sentry) == Sentry,
            "Reveal Sentry at Seventh activation before the chain link exists");
        Link(seventh, 0, true);
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Cloud, Seyfert) == Seyfert,
            "Resolve the revealed rank four by finding the normal starter");
        var starter = Make(Seyfert, CardLocation.Hand);
        bot.Hand.Add(starter);
        ClientCard returned = ai.OnSelectCard(bot.Hand.ToList(), 1, 1, HintMsg.ToDeck, false).Single();
        Check(returned == infinity, "Return the spent Infinity and keep the live starter and counter");
        bot.Hand.Remove(returned);
        EndLink();
        duel.RemoveCard(CardLocation.SpellZone, seventh, 0, 0);
        duel.AddCard(CardLocation.Grave, seventh, 0, 0, (int)CardPosition.FaceUpAttack, Seventh);
        ai.OnMove(seventh, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        menu = Menu();
        menu.SummonableCards.Add(starter);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Summon && !ai.HaveSelectedCards(),
            "The next action uses the saved normal without a stale selection");
    }

    private static void CloudResources()
    {
        Start(1, Cloud, Primal, Primal, Spiral, 24224830);
        MainPhase menu = Menu();
        menu.SummonableCards.Add(bot.Hand[0]);
        menu.MonsterSetableCards.Add(bot.Hand[0]);
        Check(!bot.HasInDeck(Primal) && ai.OnSelectIdleCmd(menu).Action == Action.SetMonster,
            "Set a stranded Cloudragon with both Primal in hand and no recruit");
        Start(1, Cloud, Primal, Primal, Spiral, 24224830);
        var grave = bot.Hand[1];
        bot.Hand.Remove(grave);
        duel.AddCard(CardLocation.Grave, grave, 0, 0, (int)CardPosition.FaceUpAttack, Primal);
        menu = Menu();
        menu.SummonableCards.Add(bot.Hand[0]);
        menu.MonsterSetableCards.Add(bot.Hand[0]);
        Check(!bot.HasInDeck(Primal) && ai.OnSelectIdleCmd(menu).Action == Action.Summon,
            "A graveyard Primal restores Cloudragon without a deck copy");
        var cloud = Monster(0, Cloud);
        bot.Hand.RemoveAt(0);
        menu = Menu();
        Activate(menu, cloud, Cloud * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Use the offered Cloudragon tribute for revival");
        Link(cloud, Cloud * 16 + 1, true);
        Check(ai.OnSelectCard(new[] { grave }, 1, 1, HintMsg.SpSummon, false).Single() == grave,
            "Recruit the offered graveyard copy");
        EndLink();
    }

    private static void ResolveLubellion()
    {
        ClientCard lubellion = bot.Hand.First(c => c.Id == Lubellion);
        bot.Hand.Remove(lubellion);
        duel.AddCard(CardLocation.Grave, lubellion, 0, 0, (int)CardPosition.FaceUpAttack, Lubellion);
        Link(lubellion, 0, true);
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Baldrake, Magnamhut) == Magnamhut,
            "Preserve the delayed search through Magnamhut");
        EndLink();
        bot.Hand.Add(Make(Magnamhut, CardLocation.Hand));
    }

    private static void CloudBridge()
    {
        Start(3, Ash, Counter);
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        ClientCard dragon = Monster(0, Dragluxion);
        dragon.RawOverlays.AddRange(new[] { Infinity, Spiral });
        Link(dragon, Dragluxion * 16, true);
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Seventh, Primal, Cloud) == Cloud,
            "With the normal spent Dragluxion takes the self-summoning Cloudragon");
        EndLink();
        var cloud = Make(Cloud, CardLocation.Hand);
        bot.Hand.Add(cloud);
        Check(ai.OnSelectChain(new[] { cloud }, new[] { Cloud * 16 }, new[] { false }) == 0,
            "Accept the on-add Cloudragon summon with no normal available");
        bot.Hand.Remove(cloud);
        bot.Graveyard.Add(Make(Cloud, CardLocation.Grave));
        Link(Monster(1, Primal), Primal * 16 + 1, true);
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Counter, Seventh, Destruction) == Seventh,
            "Primal bridges from Cloudragon to a second level eight");
        EndLink();
        var seventh = Make(Seventh, CardLocation.SpellZone);
        Link(seventh, 0, false);
        Check(Pick(HintMsg.Confirm, CardLocation.Extra, Sentry, Tachyon) == Tachyon,
            "Reveal 107 for Lubellion when the normal is spent");
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, CardLocation.Deck, Infinity, Spiral, Lubellion) == Lubellion,
            "Seventh resolves the level-eight Bystial bridge");
        EndLink();
        bot.Hand.Add(Make(Lubellion, CardLocation.Hand));
        MainPhase menu = Menu();
        Activate(menu, bot.Hand.Last(), 0);
        Activate(menu, dragon, Dragluxion * 16 + 1);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        if (action.Action == Action.Activate && action.Index == 0)
        {
            ResolveLubellion();
            menu = Menu();
            Activate(menu, bot.Hand.Last(), 0);
            Activate(menu, dragon, Dragluxion * 16 + 1);
            action = ai.OnSelectIdleCmd(menu);
        }
        Check(action.Action == Action.Activate && action.Index == 1,
            "Detach Infinity through Dragluxion before spending a graveyard Dragon on Magnamhut");
        Link(dragon, Dragluxion * 16 + 1, true);
        dragon.RawOverlays.Clear();
        bot.Graveyard.Add(Make(Infinity, CardLocation.Grave));
        bot.Graveyard.Add(Make(Spiral, CardLocation.Grave));
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Draglubion, Tachyon) == Tachyon,
            "The Bystial bridge keeps Draglubion for the second pair");
        EndLink();
        Monster(0, Tachyon);
        if (!bot.Graveyard.Any(c => c.Id == Lubellion))
            ResolveLubellion();
        Link(bot.Hand.First(c => c.Id == Magnamhut), 0, false);
        Check(Pick(HintMsg.Remove, CardLocation.Grave, Cloud, Spiral, Lubellion, Infinity) == Infinity,
            "Magnamhut banishes Infinity and preserves the other live graveyard resources");
        EndLink();
    }

    private static void BattleRace(int target, bool defense, bool lethal, bool canBattle = true)
    {
        Start(3, Counter);
        ClientCard first = Monster(0, Primal);
        ClientCard second = Monster(1, Spiral);
        ClientCard threat = Make(target, CardLocation.MonsterZone, 1);
        duel.Fields[1].MonsterZone[0] = threat;
        if (defense)
            threat.Position = (int)CardPosition.FaceUpDefence;
        MainPhase menu = Menu();
        menu.CanBattlePhase = canBattle;
        OfferRanks(menu, Dragluxion, Harbinger, Draglubion, Tachyon);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        if (!lethal)
        {
            Check(action.Action == Action.SpSummon && action.Index != 2,
                !canBattle ? "Decline the Numeron summon lock when the Battle Phase is unavailable" :
                defense ? "No Numeron damage through a defender" : "An active Timelord prevents the 9000 damage line");
            return;
        }
        Check(action.Action == Action.SpSummon && action.Index == 2,
            "Choose Draglubion over the value line for a lethal Numeron attack");
        var pair = ai.OnSelectCard(new[] { second, first }, 2, 2, HintMsg.XyzMaterial, false);
        Check(pair.Count == 2 && pair.Contains(first) && pair.Contains(second),
            "Use the two offered level eights for Draglubion");
        ai.CleanSelectMaterials();
        bot.MonsterZone[1] = null;
        var boss = Monster(0, Draglubion);
        boss.RawOverlays.AddRange(new[] { Primal, Spiral });
        menu = Menu();
        Activate(menu, boss, Draglubion * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Commit to the summon lock only for live lethal");
        Link(boss, Draglubion * 16, false);
        Check(Pick(HintMsg.RemoveXyz, CardLocation.Overlay, Spiral, Primal) == Primal,
            "Detach Primal and preserve its recovery");
        duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Harbinger, Neo, Numeron) == Numeron,
            "Summon Number 100 from the resolving Draglubion");
        EndLink();
        ClientCard finisher = Monster(1, Numeron);
        finisher.RawOverlays.Add(Tachyon);
        menu = Menu();
        Activate(menu, finisher, Numeron * 16);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate,
            "Activate the offered Numeron boost at rank total nine");
        Link(finisher, Numeron * 16, true);
        finisher.RawOverlays.Clear();
        Set(finisher, "Attack", 9000);
        EndLink();
        Check(ai.OnSelectIdleCmd(Menu()).Action == Action.ToBattlePhase,
            "Use the boosted attack in the current Battle Phase");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        duel.BattlePhase.AttackableCards.Add(finisher);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0
            && ai.OnSelectCard(new[] { threat }, 1, 1, HintMsg.AttackTarget, true).Single() == threat,
            "Attack the legal zero-ATK target with the only unlocked attacker");
    }

    private static MainPhase LinkuribohMenu(bool disabled, params int[] ranks)
    {
        Monster(0, Spiral).Position = (int)CardPosition.FaceUpDefence;
        Monster(1, Infinity);
        ClientCard raviel = Make(96345184, CardLocation.MonsterZone, 1);
        raviel.Position = (int)CardPosition.FaceUpDefence;
        duel.Fields[1].MonsterZone[0] = raviel;
        ClientCard link = Make(41999284, CardLocation.MonsterZone, 1);
        link.Sequence = 5;
        if (disabled)
            Set(link, "Disabled", 1);
        duel.Fields[1].MonsterZone[5] = link;
        MainPhase menu = Menu();
        OfferRanks(menu, ranks);
        return menu;
    }

    private static void AttackResponse()
    {
        Start(2, Ash);
        MainPhase menu = LinkuribohMenu(false, Draglubion, Harbinger, Tachyon, Dragluxion);
        MainPhaseAction action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.SpSummon && action.Index == 3,
            "An active Linkuriboh can erase the only Numeron strike, prefer the offered Dragluxion");
        var pair = ai.OnSelectCard(new[] { bot.MonsterZone[1], bot.MonsterZone[0] }, 2, 2, HintMsg.XyzMaterial, false);
        Check(pair.Count == 2 && pair.Contains(bot.MonsterZone[1]) && pair.Contains(bot.MonsterZone[0]),
            "Use the two offered Level 8 materials for the alternate route");
        ai.CleanSelectMaterials();
        bot.MonsterZone[1] = null;
        var dragon = Monster(0, Dragluxion);
        dragon.RawOverlays.AddRange(new[] { Spiral, Infinity });
        menu = Menu();
        Activate(menu, dragon, Dragluxion * 16 + 1);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.Activate, "Commit the Dragluxion rank change");
        Link(dragon, Dragluxion * 16 + 1, true);
        Check(Pick(HintMsg.SpSummon, CardLocation.Extra, Draglubion, Harbinger, Tachyon) == Tachyon,
            "Choose 107 on resolution despite the tempting damage from 97");
        EndLink();
        ClientCard boss = Monster(0, Tachyon);
        boss.RawOverlays.Add(Dragluxion);
        Monster(1, Harbinger);
        duel.Phase = DuelPhase.BattleStart;
        ai.OnNewPhase();
        Check(ai.OnSelectChain(new[] { boss }, new[] { Tachyon * 16 }, new[] { false }) == 0,
            "Use the Battle Start negate against Linkuriboh even with Harbinger present");

        Start(2, Ash);
        menu = LinkuribohMenu(false, Draglubion, Harbinger, Tachyon);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.SpSummon && action.Index == 2,
            "Use a directly offered 107 when Dragluxion is unavailable");
        Start(2, Ash);
        menu = LinkuribohMenu(true, Draglubion, Harbinger, Tachyon, Dragluxion);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.SpSummon && action.Index == 0, "A disabled Linkuriboh does not divert a winning attack");
        Start(2, Ash);
        menu = LinkuribohMenu(false, Draglubion);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.SpSummon && action.Index == 0, "Never invent an unoffered route to 107");
        Start(2, Ash);
        menu = LinkuribohMenu(false, Draglubion, Harbinger, Tachyon, Dragluxion);
        duel.Fields[1].MonsterZone[5] = null;
        duel.Fields[1].MonsterZone[1] = Make(Ash, CardLocation.MonsterZone, 1);
        duel.Fields[1].MonsterZone[1].Sequence = 1;
        Set(duel.Fields[1].MonsterZone[1], "Attack", 300);
        action = ai.OnSelectIdleCmd(menu);
        Check(action.Action == Action.SpSummon && action.Index == 0,
            "An ordinary 300 ATK monster leaves the Numeron strike available");

        foreach (bool counter in new[] { false, true })
        {
            Start(2, counter ? Counter : Ash);
            menu = LinkuribohMenu(false, Draglubion, Harbinger);
            boss = Monster(2, Tachyon);
            boss.RawOverlays.Add(Dragluxion);
            bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == Tachyon));
            action = ai.OnSelectIdleCmd(menu);
            Check((action.Action == Action.SpSummon && action.Index == 0) == counter,
                "Preserve 107's battle negate unless Transmigration can answer Linkuriboh, held counter " + counter);
        }
    }

    private static void DirectAttackers(params ClientCard[] offered)
    {
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        foreach (ClientCard card in offered)
        {
            card.CanDirectAttack = true;
            card.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = duel.BattlePhase.AttackableCards.Count;
            duel.BattlePhase.AttackableCards.Add(card);
        }
    }

    private static bool AttackIndex(int index)
    {
        BattlePhaseAction action = ai.OnSelectBattleCmd(duel.BattlePhase);
        return action.Action == BattlePhaseAction.BattleAction.Attack && action.Index == index;
    }

    private static void PrimalFinish()
    {
        Start(2);
        DirectAttackers(Monster(0, Primal), Monster(1, Draglubion), Monster(2, Magnamhut));
        Check(AttackIndex(0), "Attack with Primal before 97 absorbs the required 3000 damage");

        Start(2);
        DirectAttackers(Monster(1, Draglubion), Monster(2, Magnamhut), Monster(0, Primal));
        Check(AttackIndex(2), "Find Primal at the actual offered battle index");

        Start(2);
        ClientCard primal = Monster(0, Primal);
        Set(primal, "Disabled", 1);
        DirectAttackers(primal, Monster(1, Draglubion), Monster(2, Magnamhut));
        Check(AttackIndex(2), "Keep normal attack order when Primal cannot attach");

        Start(2);
        duel.Fields[1].LifePoints = 8501;
        DirectAttackers(Monster(0, Primal), Monster(1, Draglubion), Monster(2, Magnamhut));
        Check(AttackIndex(2), "An 8500 total falls short of 8501 LP");

        Start(2);
        duel.Fields[1].LifePoints = 5500;
        DirectAttackers(Monster(0, Primal), Monster(1, Draglubion), Monster(2, Magnamhut));
        Check(AttackIndex(2), "Keep normal order when 97 and Magnamhut alone can win");

        Start(2);
        Monster(0, Primal);
        DirectAttackers(Monster(1, Draglubion), Monster(2, Magnamhut));
        Check(AttackIndex(1), "Never count an unoffered Primal as an attacker");

        Start(2);
        DirectAttackers(Monster(0, Primal), Monster(1, Primal), Monster(2, Magnamhut));
        Check(AttackIndex(2), "Keep normal order without a Dragon Xyz");

        Start(2);
        ClientCard numeron = Monster(1, Numeron);
        Set(numeron, "Attack", 9000);
        DirectAttackers(Monster(0, Primal), numeron, Monster(2, Magnamhut));
        Check(AttackIndex(1), "Preserve an immediate winning Numeron attack");
    }

    private static void DirectLethal()
    {
        Start(3, Seventh, Ash);
        ClientCard boss = Monster(0, Tachyon);
        boss.CanDirectAttack = true;
        duel.Fields[1].LifePoints = boss.Attack;
        MainPhase menu = Menu();
        Activate(menu, bot.Hand[0], 0);
        Check(ai.OnSelectIdleCmd(menu).Action == Action.ToBattlePhase && !ai.HaveSelectedCards(),
            "Use a direct lethal 107 before resolving an optional search on turn three");
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewPhase();
        duel.BattlePhase.CanMainPhaseTwo = true;
        duel.BattlePhase.AttackableCards.Add(boss);
        BattlePhaseAction attack = ai.OnSelectBattleCmd(duel.BattlePhase);
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0,
            "Attack directly with the available Tachyon Dragon");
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
        Check(Compete().Action == Action.Activate && gate.CurrentCount == permits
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
        Check(Compete().Action == Action.Activate, "Plan before the connection retires");
        connection.Close();
        connection.Update();
        var cancellation = (CancellationTokenSource)type.GetField("disconnected", flags).GetValue(ai.Executor);
        Check(cancellation.IsCancellationRequested && ai.OnSelectIdleCmd(duel.MainPhase).Action == Action.ToEndPhase
            && !ai.HaveSelectedCards() && gate.CurrentCount == permits,
            "Disconnect cancels replay of the cached menu without leaking selections or permits");
        OpenCompetition();
        Check(Compete().Action == Action.Activate && gate.CurrentCount == permits,
            "A new duel plans independently of the disconnected one");
    }

    private static void Finishers()
    {
        Start(5, Primal, Primal, Spiral);
        bot.Hand[1].Location = CardLocation.Removed;
        bot.Banished.Add(bot.Hand[1]);
        bot.Hand.Clear();
        foreach (var card in bot.ExtraDeck.Where(x => x.Id == Numeron || x.Id == Draglubion).ToArray())
        {
            card.Location = CardLocation.Removed;
            bot.ExtraDeck.Remove(card);
            bot.Banished.Add(card);
        }
        var first = Monster(0, Primal);
        var second = Monster(1, Spiral);
        first.CanDirectAttack = second.CanDirectAttack = true;
        duel.Fields[1].LifePoints = first.Attack + second.Attack;
        var main = Menu();
        main.CanBattlePhase = true;
        OfferRanks(main, new[] { Dragluxion, Harbinger, Tachyon });
        Check(ai.OnSelectIdleCmd(main).Action == Action.ToBattlePhase,
            "Keep both attackers for direct lethal when the Numeron package is gone");

        foreach (int life in new[] { 3000, 8000 })
        {
            Start(5, Ash, Primal);
            bot.LifePoints = life;
            bot.SpellZone[1] = Make(Regained, CardLocation.SpellZone);
            duel.Fields[1].MonsterZone[2] = Make(7894706, CardLocation.MonsterZone, 1);
            var menu = Menu();
            menu.SummonableCards.Add(bot.Hand[0]);
            menu.MonsterSetableCards.Add(bot.Hand[0]);
            Check((ai.OnSelectIdleCmd(menu).Action == Action.SetMonster) == (life == 3000),
                "Regained alone cannot block a lethal attack, LP " + life);
        }
    }

    private static int Main(string[] args)
    {
        if (args.Length != 2)
            return 2;
        Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        DecksManager.Init();
        deck = Deck.Load(args[1]);
        Check(DecksManager.HasDeck("Tachyon") && deck != null && deck.Cards.Count == 40
            && deck.ExtraCards.Count == 15 && deck.ExtraCards.Any(c => Make(c.Id, CardLocation.Extra).Id == Tachyon),
            "Canonical registration and complete deck");
        StrandedLubellion();
        DelayedRecovery();
        BasicPair();
        Extension();
        Bystial();
        Interruptions();
        RecoveryAndBattle();
        InterruptedStarterAndBystials();
        RegainedTargets();
        SeventhReturn();
        SeventhInterruption();
        ThirdBystial(3, 0);
        ThirdBystial(2, Lubellion);
        ThirdBystial(3, Lubellion);
        ThirdBystial(3, Veiler);
        RegainedAfterDroll();
        MagnamhutAfterDroll();
        RegainedAfterEarlierTrigger();
        foreach (int opening in new[] { 6, 7 })
        {
            RegainedPackets(args[1], opening, false, false);
            RegainedPackets(args[1], opening, false, true);
            RegainedPackets(args[1], opening, true, false);
            RegainedPackets(args[1], opening, true, true);
        }
        RegainedChainControls();
        BaldrakeAfterXyz(args[1], false);
        BaldrakeAfterXyz(args[1], true);
        DruiswurmOrSpiral(false);
        DruiswurmOrSpiral(true);
        DruiswurmOrSpiral(true, room: 2);
        DruiswurmOrSpiral(false, target: false);
        DruiswurmOrSpiral(true, monster: false);
        DruiswurmOrSpiral(false, room: 0);
        DruiswurmOrSpiral(true, room: 1);
        DruiswurmOrSpiral(true, spent: true);
        DruiswurmBanishLocks();
        DragluxionOrSpiral(SpiralBoard.Spent);
        DragluxionOrSpiral(SpiralBoard.Spent, true);
        DragluxionOrSpiral(SpiralBoard.LiveDruiswurm);
        DragluxionOrSpiral(SpiralBoard.StrandedDruiswurm, true);
        DragluxionOrSpiral(SpiralBoard.Spare);
        DragluxionOrSpiral(SpiralBoard.Unknown);
        DragluxionOrSpiral(SpiralBoard.TachyonReady);
        DragluxionOrSpiral(SpiralBoard.LoneDragon);
        DragluxionOrSpiral(SpiralBoard.Full);
        DragluxionPromptControls(false);
        DragluxionPromptControls(true);
        SeyfertFollowUp(6, 2, false);
        SeyfertFollowUp(6, 1, false);
        SeyfertFollowUp(6, 2, true);
        SeyfertFollowUp(6, 1, true);
        SeyfertFollowUp(7, 3, true, false);
        SeyfertFollowUp(7, 3, false);
        SeyfertFollowUp(7, 2, false);
        SeyfertFollowUp(7, 1, false);
        SeyfertFollowUp(7, 2, true);
        SeyfertFollowUp(7, 1, true);
        MagnamhutRecoveryOrder(Lubellion);
        MagnamhutRecoveryOrder(Primal, Primal);
        MagnamhutRecoveryOrder(Spiral, Lubellion);
        MagnamhutRecoveryOrder(Spiral, Baldrake, Druiswurm);
        MagnamhutKeepsSatellite();
        MagnamhutKeepsSatellite(Lubellion);
        MagnamhutKeepsSatellite(Druiswurm);
        MagnamhutKeepsSatellite(Lubellion, exhausted: true);
        MagnamhutExtraRecovery(exhausted: false, loseHandTarget: true);
        MagnamhutExtraRecovery(exhausted: false, loseHandTarget: false);
        MagnamhutExtraRecovery(exhausted: true, loseHandTarget: false, unknownSlot: true);
        MagnamhutExtraRecovery(exhausted: true, loseHandTarget: false);
        InterruptedMenu();
        CloudResources();
        CloudBridge();
        BattleRace(Ash, false, true);
        BattleRace(Ash, true, false);
        BattleRace(Ash, false, false, false);
        BattleRace(7733560, false, false);
        Finishers();
        DirectLethal();
        AttackResponse();
        PrimalFinish();
        BudgetChecks();
        Console.WriteLine("Passed {0} Tachyon checks.", checks);
        return 0;
    }
}
