// From a WindBot output directory in a Visual Studio Developer PowerShell:
// csc /langversion:6 /r:WindBot.exe /out:VampireChecks.exe <path-to-this-file>
// .\VampireChecks.exe <absolute-path-to-DeckWorkshop\Data\standard\cards.cdb>
// Synthetic observations only. The server supplies the legal offers in a duel.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using L = YGOSharp.OCGWrapper.Enums.CardLocation;

internal static class VampireChecks
{
    private static Duel _duel;
    private static GameAI _ai;
    private static int _checks;

    private static void Start()
    {
        _duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1 };
        string[] lines = File.ReadAllLines("Decks/AI_Vampire.ydk");
        var main = lines.TakeWhile(x => x != "#extra").Where(x => x.Length > 0 && char.IsDigit(x[0]))
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        var extra = lines.SkipWhile(x => x != "#extra").Skip(1).TakeWhile(x => x != "!side")
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        if (main.Count != 40 || extra.Count != 15 || main.Concat(extra).Contains(null))
            throw new Exception("Vampire deck mismatch");
        _duel.Fields[0].Init(40, 0, 0);
        _duel.Fields[0].SetInitialDeck(main);
        _duel.Fields[1].Init(40, 0, 1);
        _duel.Fields[0].LifePoints = _duel.Fields[1].LifePoints = 8000;
        foreach (NamedCard card in extra)
            _duel.Fields[0].ExtraDeck.Add(Card(card.Id, L.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), _duel);
        _ai.Executor = new VampireExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static ClientCard Card(int id, L loc, int player = 0)
    {
        var card = new ClientCard(id, loc, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        foreach (string key in new[] { "Type", "Level", "Attack", "Defense", "Race" })
            typeof(ClientCard).GetProperty(key).SetValue(card, card.Data.GetType().GetProperty(key).GetValue(card.Data));
        return card;
    }

    private static ClientCard Put(int id, L loc, int seq = 0, int player = 0)
    {
        ClientCard card = Card(id, loc, player);
        _duel.AddCard(loc, card, player, seq, card.Position, id);
        return card;
    }

    private static void Link(ClientCard card, int offset = 0)
    {
        _duel.SolvingChainIndex = 0;
        _ai.OnChaining(card, card.Controller);
        _duel.LastChainPlayer = card.Controller;
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
    }

    private static void End()
    {
        _ai.OnChainEnd();
        _duel.SolvingChainIndex = 0;
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.LastChainPlayer = -1;
        _duel.NegatedChainIndexList.Clear();
    }

    private static int Pick(int hint, L location, params int[] ids)
    {
        return _ai.OnSelectCard(ids.Select(id => Card(id, location)).ToList(), 1, 1, hint, false).Single().Id;
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("OK " + name);
        _checks++;
    }

    private const int Ghost = 90299015, Retainer = 70645913, Familiar = 34250214, Grace = 40607210;
    private const int Scarlet = 79523365, Shadow = 14212201, Domain = 5795882, Desire = 69700783;
    private const int Doomking = 39185163, Voivode = 4918855, Sucker = 37129797, World = 4064256;
    private const int Mezuki = 92826944, Beatrice = 27552504, Fraulein = 6039967;
    private const int Uni = 49959355, Bloom = 92964816, Banshee = 66570171, Burial = 81439173;
    private const int Ash = 14558127, Domination = 68688135, Called = 24224830, Sheridan = 32302078;

    private static ClientCard Draw(int id)
    {
        var field = _duel.Fields[0];
        typeof(ClientField).GetMethod("TrackRemoveFromDeck", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(field, new object[] { id });
        field.Deck.RemoveAt(field.Deck.Count - 1);
        return Put(id, L.Hand);
    }

    private static void Move(ClientCard card, L location, int slot = 0)
    {
        var from = card.Location;
        _duel.RemoveCard(from, card, 0, card.Sequence);
        _duel.AddCard(location, card, 0, slot, card.Position, card.Id);
        _ai.OnMove(card, 0, (int)from, 0, (int)location);
    }

    private static void Normal(ClientCard monster)
    {
        Move(monster, L.MonsterZone);
        _duel.LastSummonPlayer = 0;
        _ai.OnSummoning();
    }

    private static void Solve(int index, bool negated = false)
    {
        _duel.SolvingChainIndex = index;
        if (negated)
            _duel.NegatedChainIndexList.Add(index);
        _ai.OnChainSolved(index);
        if (index == 1)
            End();
    }

    private static MainPhase Menu()
    {
        return _duel.MainPhase = new MainPhase { CanEndPhase = true };
    }

    private static void Offer(MainPhase menu, ClientCard card, int index, int desc = 0)
    {
        menu.ActivableCards.Add(card);
        menu.ActivableIndexes.Add(index);
        menu.ActivableDescs.Add(desc);
    }

    private static void RivalNormals()
    {
        Start();
        ClientCard ghost = Draw(Ghost);
        ClientCard familiar = Draw(Familiar);
        ClientCard uni = Draw(Uni);
        ClientCard world = Draw(World);
        Draw(Ash);
        var menu = Menu();
        uni.ActionIndex[0] = 3;
        ghost.ActionIndex[0] = 8;
        familiar.ActionIndex[0] = 6;
        menu.SummonableCards.Add(uni);
        menu.SummonableCards.Add(familiar);
        menu.SummonableCards.Add(ghost);
        Offer(menu, world, 4);
        var action = _ai.OnSelectIdleCmd(menu);
        if (action.Action == MainPhaseAction.MainAction.Activate && action.Index == 4)
        {
            Move(world, L.SpellZone, 5);
            Link(world);
            Solve(1);
            menu = Menu();
            menu.SummonableCards.Add(uni);
            menu.SummonableCards.Add(familiar);
            menu.SummonableCards.Add(ghost);
            action = _ai.OnSelectIdleCmd(menu);
        }
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 3,
            "Uni-Zombie wins the competing Normal Summons for Doomking and Sucker");
        Normal(uni);
        menu = Menu();
        if (world.Location == L.Hand)
            Offer(menu, world, 4);
        Offer(menu, uni, 9, Uni * 16);
        Offer(menu, uni, 2, Uni * 16 + 1);
        action = _ai.OnSelectIdleCmd(menu);
        if (action.Action == MainPhaseAction.MainAction.Activate && action.Index == 4)
        {
            Move(world, L.SpellZone, 5);
            Link(world);
            Solve(1);
            menu = Menu();
            Offer(menu, uni, 9, Uni * 16);
            Offer(menu, uni, 2, Uni * 16 + 1);
            action = _ai.OnSelectIdleCmd(menu);
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 2 && world.Location == L.SpellZone,
            "activate World before milling Bloom");
        Link(uni, 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToGrave, L.Deck, Retainer, Bloom, Banshee) == Bloom, "World enables the Doomking branch");
        Solve(1);
    }

    private static void GhostInterrupted()
    {
        Start();
        ClientCard ghost = Draw(Ghost);
        ClientCard grace = Draw(Grace);
        ClientCard oneForOne = Draw(2295440);
        ClientCard mezuki = Draw(Mezuki);
        ClientCard trap = Draw(Domination);
        var menu = Menu();
        ghost.ActionIndex[0] = 6;
        mezuki.ActionIndex[0] = 5;
        menu.SummonableCards.Add(mezuki);
        menu.SummonableCards.Add(ghost);
        Offer(menu, oneForOne, 2);
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 6,
            "with Grace in hand, open Ghost before spending One for One");
        Normal(ghost);
        Check(_ai.OnSelectEffectYn(ghost, Ghost * 16), "Ghost starts while One for One is held");
        Link(ghost);
        Check(_ai.OnSelectCard(new[] { trap, grace }, 1, 1, HintMsg.ToGrave, false).Single() == grace,
            "Grace is paid before the opponent can respond");
        Move(grace, L.Grave);
        Link(Put(Ash, L.Grave, 0, 1));
        Solve(2);
        Solve(1, true);
        menu = Menu();
        Offer(menu, oneForOne, 7);
        action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 7 &&
            grace.Location == L.Grave && trap.Location == L.Hand && !_ai.HaveSelectedCards(),
            "replan to One for One after Ash with Grace still paid and no stale Ghost search");
        Move(oneForOne, L.SpellZone);
        Link(oneForOne);
        Check(_ai.OnSelectCard(new[] { mezuki }, 1, 1, HintMsg.ToGrave, false).Single() == mezuki,
            "pay the live Mezuki instead of retrying the lost Grace");
        Move(mezuki, L.Grave);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, L.Deck, Bloom, Familiar) == Familiar,
            "One for One chooses Familiar to find Shadow after the failed Ghost search");
        Solve(1);
    }

    private static void UniModes(bool bansheeInHand)
    {
        Start();
        var uni = Draw(Uni);
        var fuel = Draw(bansheeInHand ? Banshee : Bloom);
        var ash = Draw(Ash);
        Draw(Called);
        Draw(Ash);
        Normal(uni);
        var menu = Menu();
        Offer(menu, uni, 9, Uni * 16);
        Offer(menu, uni, 2, Uni * 16 + 1);
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == (bansheeInHand ? 9 : 2),
            bansheeInHand ? "discard the drawn Banshee first" : "mill Banshee before discarding the drawn Bloom");
        Link(uni, bansheeInHand ? 0 : 1);
        Check(_ai.OnSelectCard(new[] { uni }, 1, 1, HintMsg.Faceup, false).Single() == uni,
            "Uni-Zombie targets an offered face-up monster");
        _duel.SolvingChainIndex = 1;
        if (bansheeInHand)
            Check(_ai.OnSelectCard(new[] { ash, fuel }, 1, 1, HintMsg.Discard, false).Single() == fuel,
                "select Banshee on the discard prompt at resolution");
        else
            Check(Pick(HintMsg.ToGrave, L.Deck, Mezuki, Banshee) == Banshee,
                "the deck effect sends Banshee when Bloom is already held");
        Solve(1);
    }

    private static void GhostRoute()
    {
        Start();
        ClientCard ghost = Put(Ghost, L.MonsterZone);
        Put(Retainer, L.Hand);
        Check(_ai.OnSelectEffectYn(ghost, -1), "Ghost starts with a spare Vampire");
        Link(ghost);
        Check(Pick(HintMsg.ToGrave, L.Hand, Shadow, Retainer) == Retainer, "Preserve Shadow for the tribute");
        Link(Card(14558127, L.Grave, 1));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, Scarlet, Shadow, Grace) == Grace, "Ghost search uses the solving link");
        Check(Pick(HintMsg.ToGrave, L.Deck, Familiar, Retainer) == Retainer, "Retainer mill");
        End();
        var grace = Put(Grace, L.Hand);
        ClientCard retainer = Put(Retainer, L.Grave);
        Check(_ai.OnSelectEffectYn(retainer, Retainer * 16 + 1), "Retainer revival");
        Link(retainer, 1);
        Check(_ai.OnSelectCard(new[] { ghost, grace }, 1, 1, HintMsg.ToGrave, false).Single() == grace,
            "Retainer pays Grace before Ghost");
        Move(grace, L.Grave);
        End();
        Link(Put(Retainer, L.MonsterZone, 1));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, Domain, Desire) == Desire, "Retainer finds Desire");
        End();
        Link(Card(Desire, L.SpellZone));
        Check(_ai.OnSelectOption(new[] { Desire * 16 + 1, Desire * 16 }) == 1, "Choose level mode by offered index");
        Check(Pick(HintMsg.Faceup, L.MonsterZone, Retainer, Ghost) == Ghost, "Level target is Ghost");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToGrave, L.Deck, Grace, Familiar) == Familiar, "Mill Familiar");
        End();
        Link(Card(Familiar, L.Grave), 1);
        Check(Pick(HintMsg.ToGrave, L.MonsterZone, Retainer, Ghost) == Ghost, "Familiar sends Ghost");
        End();
        Put(Ghost, L.Grave);
        Link(Card(Familiar, L.MonsterZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, Ghost, Shadow) == Shadow, "Familiar finds Shadow");
        End();
        Link(Card(Shadow, L.MonsterZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, L.Deck, Voivode, Scarlet) == Scarlet, "Shadow recruits Scarlet");
    }

    private static void DomainRoute()
    {
        Start();
        Put(Domain, L.SpellZone);
        Link(Card(Familiar, L.Grave), 1);
        Check(Pick(HintMsg.ToGrave, L.SpellZone, Desire, Domain) == Domain, "Use the spent Domain");
        End();
        ClientCard familiar = Put(Familiar, L.MonsterZone);
        Link(familiar);
        Check(Pick(HintMsg.AddToHand, L.Deck, Shadow, Ghost) == Ghost, "Domain opening finds Ghost");
        End();
        Link(Put(Ghost, L.MonsterZone, 1));
        Check(Pick(HintMsg.AddToHand, L.Deck, Grace, Shadow) == Shadow, "With Familiar in play find Shadow");
        End();
        _duel.Fields[0].MonsterZone[1] = null;
        Link(Card(Desire, L.SpellZone));
        Check(Pick(HintMsg.ToGrave, L.Deck, Retainer, Grace) == Grace, "Level-six Familiar route mills Grace");
        End();
        typeof(ClientCard).GetProperty("Level").SetValue(familiar, 6);
        ClientCard retainer = Put(Retainer, L.MonsterZone, 1);
        familiar.OpParam1 = retainer.OpParam1 = 1;
        Check(_ai.OnSelectTribute(new[] { familiar, retainer }, 1, 1, HintMsg.Tribute, false).Single() == retainer,
            "Preserve the raised Level 6 for Beatrice");
        Put(Sucker, L.MonsterZone, 5);
        Put(Scarlet, L.Grave);
        Link(Card(Beatrice, L.MonsterZone), 1);
        Check(Pick(HintMsg.ToGrave, L.Deck, 66570171, Mezuki) == Mezuki, "Beatrice sends Mezuki");
        End();
        Link(Card(Mezuki, L.Grave));
        Check(Pick(HintMsg.SpSummon, L.Grave, Shadow, Scarlet) == Scarlet, "Revive Scarlet for Sucker");
    }

    private static void WorldOpening()
    {
        Start();
        ClientField bot = _duel.Fields[0];
        Put(World, L.SpellZone, 5);
        ClientCard ghost = Put(Ghost, L.MonsterZone);
        ClientCard familiar = Put(Familiar, L.Hand);
        Link(ghost);
        Check(Pick(HintMsg.ToGrave, L.Hand, Retainer, Familiar) == Familiar,
            "World opening uses Familiar as Ghost's cost");
        bot.Hand.Remove(familiar);
        familiar = Put(Familiar, L.Grave);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, Grace, Shadow, Scarlet) == Scarlet,
            "Ghost finds the revival cost");
        Check(Pick(HintMsg.ToGrave, L.Deck, Familiar, Retainer) == Retainer,
            "keep Retainer in reserve");
        End();
        ClientCard scarlet = Put(Scarlet, L.Hand);
        ClientCard retainer = Put(Retainer, L.Grave);
        Check(!_ai.OnSelectEffectYn(retainer, -1) && _ai.OnSelectEffectYn(familiar, -1),
            "Familiar goes before Retainer when Sucker is available");
        Link(familiar, 1);
        Check(_ai.OnSelectCard(new[] { ghost, scarlet }, 1, 1, HintMsg.ToGrave, false).Single() == scarlet,
            "Familiar keeps Ghost as the second Link Material");
        bot.Hand.Remove(scarlet);
        bot.Graveyard.Remove(familiar);
        Put(Scarlet, L.Grave);
        End();
        familiar = Put(Familiar, L.MonsterZone, 1);
        Link(familiar);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, Shadow, Voivode) == Voivode,
            "find Voivode before summoning Sucker");
        bot.SpellZone[5] = null;
        Check(Pick(HintMsg.AddToHand, L.Deck, Voivode, Shadow) == Shadow,
            "removal of World restores the Shadow route");
        Put(World, L.SpellZone, 5);
        Put(Voivode, L.Hand);
        End();
        Check(!_ai.OnSelectEffectYn(retainer, -1), "Retainer preserves the Link pair");
        ClientCard spare = Put(Retainer, L.MonsterZone, 2);
        _duel.MainPhase.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == Sucker));
        Check(_ai.OnSelectIdleCmd(_duel.MainPhase).Action == MainPhaseAction.MainAction.SpSummon,
            "Link Summon Sucker with the offered pair");
        var materials = _ai.OnSelectCard(new[] { spare, familiar, ghost }, 2, 2, HintMsg.LinkMaterial, false);
        Check(materials.Contains(ghost) && materials.Contains(familiar), "Ghost must reach the GY even with another body");
        bot.MonsterZone[0] = bot.MonsterZone[1] = bot.MonsterZone[2] = null;
        Put(Ghost, L.Grave);
        Put(Sucker, L.MonsterZone, 5);
        Check(!_ai.OnSelectEffectYn(retainer, -1), "reserve Voivode for the opponent's Main Phase");
        bot.SpellZone[5] = null;
        Check(_ai.OnSelectEffectYn(retainer, -1), "re-evaluate the servant after losing World");
    }

    private static void Interruptions()
    {
        Start();
        ClientCard ghost = Put(Ghost, L.MonsterZone);
        Put(Grace, L.Hand);
        Link(Card(94145021, L.Grave, 1));
        _duel.SolvingChainIndex = 1;
        _ai.OnChainSolved(1);
        End();
        Check(!_ai.OnSelectEffectYn(ghost, -1) && !_ai.HaveSelectedCards(), "No Ghost cost into resolved Droll");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(_ai.OnSelectEffectYn(ghost, -1), "Search available after turn reset");
        _duel.Fields[0].LifePoints = 500;
        Check(!_ai.OnSelectEffectYn(Card(Familiar, L.MonsterZone), Familiar * 16), "Refuse lethal search payment");
        _duel.Fields[0].LifePoints = 2000;
        Check(!_ai.OnSelectEffectYn(Card(Grace, L.Grave), Grace * 16), "Refuse lethal revival");
        Check(!_ai.OnSelectEffectYn(Card(Grace, L.MonsterZone), Grace * 16 + 1), "No free graveyard setup for opponent");
        Start();
        _duel.Player = 1;
        Put(World, L.SpellZone, 5);
        ClientCard sucker = Put(Sucker, L.MonsterZone, 5);
        ClientCard quick = Put(Ghost, L.Grave);
        Put(Voivode, L.Hand);
        ClientCard first = Put(14558127, L.MonsterZone, 0, 1);
        Check(!_ai.OnSelectEffectYn(quick, -1), "Hold Voivode for the second opposing tribute");
        ClientCard second = Put(59438930, L.MonsterZone, 1, 1);
        Check(_ai.OnSelectEffectYn(quick, -1), "World and Sucker enable the opposing-turn summon");
        Link(quick);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.Summon, L.Hand, Shadow, Voivode) == Voivode, "Take two opposing monsters");
        first.OpParam1 = second.OpParam1 = sucker.OpParam1 = 1;
        var tributes = _ai.OnSelectTribute(new[] { sucker, first, second }, 2, 2, HintMsg.Tribute, false);
        Check(tributes.Count == 2 && !tributes.Contains(sucker), "Preserve Sucker with legal opposing tributes");
        End();
        Check(!_ai.OnSelectEffectYn(quick, -1), "Ghost use tracked even after interrupted summon");
        _duel.Turn++;
        _ai.OnNewTurn();
        _duel.Fields[0].MonsterZone[5] = null;
        Check(!_ai.OnSelectEffectYn(quick, -1), "Removed Sucker retires opposing tributes");
        Link(first);
        ClientCard king = Put(Doomking, L.MonsterZone);
        Check(_ai.OnSelectEffectYn(king, Doomking * 16), "Respond to opposing Zombie");
        Link(king);
        _duel.SolvingChainIndex = 2;
        Check(_ai.OnSelectOption(new[] { Doomking * 16 + 2, Doomking * 16 + 1 }) == 1, "Doomking prefers negate");
        Check(_ai.OnSelectOption(new[] { Doomking * 16 + 2 }) == 0, "Take the remaining banish option");
        Check(_ai.OnSelectCard(new[] { king, first }, 1, 1, HintMsg.Remove, false).Single() == first,
            "Banish their monster over Doomking");
        End();
        _duel.Fields[0].BattlingMonster = Put(Familiar, L.MonsterZone, 1);
        _duel.Fields[1].BattlingMonster = Put(Shadow, L.MonsterZone, 2, 1);
        Check(_ai.OnSelectEffectYn(Put(Fraulein, L.MonsterZone, 2), Fraulein * 16 + 1), "Fraulein wins combat");
        int difference = _duel.Fields[1].BattlingMonster.Attack - _duel.Fields[0].BattlingMonster.Attack;
        Check(_ai.OnAnnounceNumber(new[] { 100, difference + 100, 3000 }) == 1, "Pay the smallest winning amount");
    }

    private static void ZombieControl()
    {
        Start();
        ClientCard uni = Put(49959355, L.MonsterZone);
        Check(!_ai.OnSelectEffectYn(uni, uni.Id * 16), "No discard without grave value");
        Check(_ai.OnSelectEffectYn(uni, uni.Id * 16 + 1), "Uni-Zombie can send from deck");
        Link(uni, 1);
        Check(Pick(HintMsg.ToGrave, L.Deck, 92964816, 66570171) == 66570171, "Banshee before Bloom");
        End();
        ClientCard banshee = Put(66570171, L.Grave);
        Check(_ai.OnSelectEffectYn(banshee, banshee.Id * 16), "Banshee establishes World");
        Put(World, L.SpellZone, 5);
        Check(!_ai.OnSelectEffectYn(banshee, banshee.Id * 16), "Retain Banshee with World active");
        Link(Card(81439173, L.SpellZone));
        Check(Pick(HintMsg.ToGrave, L.Deck, 66570171, 92964816) == 92964816, "Burial into Bloom");
        End();
        Link(Card(92964816, L.Grave));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, Shadow, Doomking) == Doomking, "Bloom finds Doomking");
        Check(_ai.OnSelectOption(new[] { 1190, 1152 }) == 1, "Special Summon using World");
        End();
        Link(uni);
        ClientCard king = Put(Doomking, L.MonsterZone, 1);
        Check(!_ai.OnSelectEffectYn(king, Doomking * 16), "Do not negate our own Zombie");
        Put(14558127, L.MonsterZone, 0, 1);
        Check(_ai.OnSelectEffectYn(king, Doomking * 16), "Doomking can banish from a friendly link");
        Link(king);
        _duel.SolvingChainIndex = 2;
        Check(_ai.OnSelectOption(new[] { Doomking * 16 + 1, Doomking * 16 + 2 }) == 1,
            "Banish instead of negating Uni-Zombie");
        End();
        Link(uni);
        Check(!_ai.OnSelectEffectYn(king, Doomking * 16), "No second friendly banish this turn");
        End();
        _duel.Turn++;
        _ai.OnNewTurn();
        Link(uni);
        Check(_ai.OnSelectEffectYn(king, Doomking * 16), "Doomking reset");
        End();
        Link(Card(Voivode, L.MonsterZone));
        ClientCard first = Card(14558127, L.Grave, 1);
        ClientCard second = Card(59438930, L.Grave, 1);
        var choices = _ai.OnSelectCard(new[] { first, second }, 1, 2, HintMsg.SpSummon, false);
        Check(choices.Count == 2 && choices.Contains(first) && choices.Contains(second), "Voivode takes two offered bodies");
    }

    private static void ReplayUni()
    {
        Start();
        ClientCard bloom = Draw(Bloom);
        ClientCard uni = Draw(Uni);
        Draw(Shadow);
        ClientCard second = Draw(Uni);
        ClientCard retainer = Draw(Retainer);
        var menu = Menu();
        int index = 0;
        foreach (var card in new[] { bloom, uni, second, retainer })
        {
            card.ActionIndex[0] = ++index;
            menu.SummonableCards.Add(card);
        }
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Summon && (action.Index == 2 || action.Index == 3),
            "a drawn Bloom and two copies of Uni-Zombie choose a real Uni-Zombie offer");
        if (action.Index == 3)
            uni = second;
        Normal(uni);
        menu = Menu();
        Offer(menu, uni, 9, Uni * 16);
        Offer(menu, uni, 2, Uni * 16 + 1);
        action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 2,
            "preserve Bloom for the second effect in the two Uni-Zombie hand");
        Link(uni, 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.ToGrave, L.Deck, Banshee, Mezuki, Doomking) == Banshee, "mill Banshee before Bloom");
        var banshee = Draw(Banshee);
        Move(banshee, L.Grave);
        Solve(1);
        Check(_ai.OnSelectChain(new[] { banshee }, new[] { Banshee * 16 }, new[] { false }) == 0,
            "take Banshee's graveyard activation");
        Link(banshee);
        Move(banshee, L.Removed);
        Move(Draw(World), L.SpellZone, 5);
        Solve(1);
        menu = Menu();
        Offer(menu, uni, 1, Uni * 16);
        action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1,
            "use the remaining discard effect with World active");
        Link(uni);
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectCard(_duel.Fields[0].Hand, 1, 1, HintMsg.Discard, false).Single() == bloom,
            "discard Bloom over Shadow, Retainer and the second Uni-Zombie");
        Move(bloom, L.Grave);
        Solve(1);
        Check(_ai.OnSelectEffectYn(bloom, Bloom * 16), "accept Bloom after World is live");
        Link(bloom);
        Move(bloom, L.Removed);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, L.Deck, Shadow, Doomking) == Doomking &&
            _ai.OnSelectOption(new[] { 1190, 1152 }) == 1, "Bloom now summons Doomking instead of searching Shadow");
        Solve(1);
    }

    private static void ReplayBanshee()
    {
        Start();
        ClientCard banshee = Draw(Banshee);
        ClientCard world = Draw(World);
        Draw(Scarlet);
        Draw(Doomking);
        ClientCard spare = Draw(World);
        Move(world, L.SpellZone, 5);
        Link(world);
        Solve(1);
        var menu = Menu();
        banshee.ActionIndex[0] = 4;
        menu.SummonableCards.Add(banshee);
        Offer(menu, spare, 6);
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 4,
            "summon Banshee to protect the active World on an empty field");
    }

    private static bool Flag(string name)
    {
        var state = typeof(VampireExecutor).GetField("_used", BindingFlags.Instance | BindingFlags.NonPublic);
        var flags = (Enum)state.GetValue(_ai.Executor);
        return flags.HasFlag((Enum)Enum.Parse(flags.GetType(), name));
    }

    private static bool Permits(int id, bool normal)
    {
        var capture = typeof(VampireExecutor).GetMethod("Capture", BindingFlags.Instance | BindingFlags.NonPublic);
        var position = capture.Invoke(_ai.Executor, new object[] { Menu() });
        var check = position.GetType().GetMethod(normal ? "CanNormal" : "CanSpecial");
        return (bool)check.Invoke(position, normal ? new object[] { id }
            : check.GetParameters().Length == 2 ? new object[] { id, L.Extra } : new object[] { id, L.Extra, false });
    }

    private static void PaidDomain(bool negated)
    {
        Start();
        ClientCard domain = Draw(Domain);
        ClientCard familiar = Draw(Familiar);
        Draw(Ash);
        Draw(Ash);
        Draw(Called);
        Move(domain, L.SpellZone);
        Link(domain, -Domain * 16); // Standalone card activation uses description zero.
        Solve(1);
        Link(domain);
        _duel.Fields[0].LifePoints -= 500;
        if (negated)
        {
            Link(Put(96474800, L.SpellZone, 0, 1));
            Solve(2);
        }
        Solve(1, negated);
        Check(Flag("DomainPaid") == !negated && _duel.Fields[0].LifePoints == 7500,
            negated ? "negating Domain does not refund its cost or grant the extra summon"
                : "Domain grants the extra summon on resolution");
        Normal(familiar);
        Move(familiar, L.Grave);
        Put(41999284, L.MonsterZone, 5);
        Link(familiar, 1);
        Check(_ai.OnSelectCard(new[] { domain }, 1, 1, HintMsg.ToGrave, false).Single() == domain,
            "Familiar pays the face-up Domain");
        Move(domain, L.Grave);
        Move(familiar, L.MonsterZone);
        Solve(1);
        Check(Flag("DomainPaid") == !negated, "Domain leaving the field preserves the observed resolution");
        Check(Permits(Shadow, true) == !negated && !Permits(Uni, true),
            "only a resolved Domain grants an additional Vampire Normal Summon");
        if (negated)
            return;
        var shadow = Draw(Shadow);
        var menu = Menu();
        shadow.ActionIndex[0] = 4;
        menu.SummonableCards.Add(shadow);
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 4,
            "the resolved Domain still permits Shadow after normal Familiar");
    }

    private static void BloomRestriction(bool negated)
    {
        Start();
        Put(World, L.SpellZone, 5);
        var bloom = Put(Bloom, L.Grave);
        Link(bloom);
        Move(bloom, L.Removed);
        if (negated)
        {
            Link(Put(Ash, L.Grave, 0, 1));
            Solve(2);
        }
        Solve(1, negated);
        Check(Flag("ZombieOnly") == !negated && _duel.Fields[0].Banished.Contains(bloom),
            negated ? "negated Bloom stays banished without locking the Extra Deck"
                : "resolved Bloom locks later Special Summons to Zombies, even with World active");
        Check(Permits(Sheridan, false) && Permits(Beatrice, false) == negated && Permits(41999284, false) == negated,
            "Bloom considers printed Extra Deck races before World can change them");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(!Flag("ZombieOnly"), "the Bloom restriction expires at the turn boundary");
    }

    private static void PreserveGrantedSummon()
    {
        Start();
        var ghost = Draw(Ghost);
        Normal(ghost);
        Move(ghost, L.Grave);
        var retainer = Put(Retainer, L.MonsterZone);
        var shadow = Draw(Shadow);
        var domain = Draw(Domain);
        Move(domain, L.SpellZone);
        Link(domain, -Domain * 16);
        Solve(1);
        var before = Menu();
        Offer(before, domain, 6, Domain * 16);
        var action = _ai.OnSelectIdleCmd(before);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 6,
            "pay Domain to grant the extra summon before using Ghost");
        Link(domain);
        _duel.Fields[0].LifePoints -= 500;
        Solve(1);
        Check(Flag("DomainPaid") && _ai.OnSelectChain(new[] { ghost }, new[] { Ghost * 16 + 1 },
            new[] { false }) == -1, "preserve Ghost in the quick window before the next idle packet");
        var after = Menu();
        shadow.ActionIndex[0] = 8;
        after.SummonableCards.Add(shadow);
        Offer(after, ghost, 1, Ghost * 16 + 1);
        action = _ai.OnSelectIdleCmd(after);
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 8,
            "use Domain's granted Normal Summon for Shadow while Ghost stays in the graveyard");
        Move(retainer, L.Removed);
        Normal(shadow);
        Check(_ai.OnSelectEffectYn(shadow, Shadow * 16), "accept Shadow's recruitment after the Domain tribute");
        Link(shadow);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, L.Deck, Scarlet, Voivode) == Voivode,
            "recruit Voivode when Scarlet could only revive Ghost for another 1000 LP");
        Solve(1);
    }

    private static void ServantSpace()
    {
        Start();
        var ghost = Put(Ghost, L.MonsterZone);
        Put(Uni, L.MonsterZone, 1);
        Put(Uni, L.MonsterZone, 2);
        Put(Mezuki, L.MonsterZone, 3);
        Put(Banshee, L.MonsterZone, 4);
        var grace = Draw(Grace);
        var servant = Put(Retainer, L.Grave);
        var menu = Menu();
        Offer(menu, servant, 4, Retainer * 16 + 1);
        var action = _ai.OnSelectIdleCmd(menu);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 4,
            "Retainer's cost can free a zone even when all five Main Monster Zones are occupied");
        Link(servant, 1);
        Check(_ai.OnSelectCard(new[] { ghost }, 1, 1, HintMsg.ToGrave, false).Single() == ghost &&
            grace.Location == L.Hand, "the only offered field payment makes the summon legal");
        Move(ghost, L.Grave);
        Move(servant, L.MonsterZone);
        Solve(1);

        Start();
        Put(47355498, L.SpellZone, 5, 1);
        var capture = typeof(VampireExecutor).GetMethod("Capture", BindingFlags.Instance | BindingFlags.NonPublic);
        var position = capture.Invoke(_ai.Executor, new object[] { Menu() });
        var special = position.GetType().GetMethod("CanSpecial");
        Check(!(bool)special.Invoke(position, new object[] { Retainer, L.Grave, true }),
            "a vacant zone cannot override Necrovalley's graveyard restriction");
    }

    private static void BattleAndStandby()
    {
        Start();
        _duel.Player = 1;
        _duel.Turn = 2;
        _ai.OnNewTurn();
        _duel.Phase = DuelPhase.Standby;
        _ai.OnNewPhase();
        Put(World, L.SpellZone, 5);
        var king = Put(Doomking, L.Grave);
        Check(_ai.OnSelectEffectYn(king, Doomking * 16 + 3), "take the Standby revival with World face up");
        Link(king, 3);
        Move(king, L.MonsterZone);
        Solve(1);
        _duel.Phase = DuelPhase.DamageCal;
        _ai.OnNewPhase();
        var ours = _duel.Fields[0].BattlingMonster = Put(Familiar, L.MonsterZone, 1);
        var theirs = _duel.Fields[1].BattlingMonster = Put(Shadow, L.MonsterZone, 0, 1);
        var fraulein = Put(Fraulein, L.MonsterZone, 2);
        typeof(ClientCard).GetProperty("Attack").SetValue(theirs, ours.Attack + 3000);
        Check(!_ai.OnSelectEffectYn(fraulein, Fraulein * 16 + 1), "Fraulein cannot pay over 3000 to win");
        typeof(ClientCard).GetProperty("Attack").SetValue(theirs, ours.Attack + 2900);
        _duel.Fields[0].LifePoints = 3000;
        Check(!_ai.OnSelectEffectYn(fraulein, Fraulein * 16 + 1), "reject a payment that would leave zero LP");
        _duel.Fields[0].LifePoints = 3100;
        Check(_ai.OnSelectEffectYn(fraulein, Fraulein * 16 + 1) &&
            _ai.OnAnnounceNumber(new[] { 2900, 3000, 100 }) == 1, "allow the 3000 cap with 100 LP remaining");

        Start();
        _duel.Turn = 3;
        _ai.OnNewTurn();
        var shadow = Put(Shadow, L.MonsterZone);
        Link(shadow);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, L.Deck, Voivode) == Voivode, "Shadow recruits the offered Voivode");
        var recruit = Put(Voivode, L.MonsterZone, 1);
        _ai.OnMove(recruit, 0, (int)L.Deck, 0, (int)L.MonsterZone);
        Solve(1);
        Check(Flag("ShadowAttack"), "only a successful Shadow recruitment restricts attacks");
        _duel.Phase = DuelPhase.BattleStep;
        _ai.OnNewPhase();
        var battle = new BattlePhase { CanMainPhaseTwo = true };
        recruit.ActionIndex[1] = 3;
        recruit.CanDirectAttack = true;
        battle.AttackableCards.Add(recruit);
        var choice = _ai.OnSelectBattleCmd(battle);
        Check(choice.Action == BattlePhaseAction.BattleAction.Attack && choice.Index == 3,
            "only Shadow's recruited monster is offered for battle");
    }

    private static void FrauleinPayment(int opponent, int enemyLife, int life, int expected, bool defense = false)
    {
        Start();
        _duel.Turn = 3;
        _duel.Fields[0].LifePoints = life;
        _duel.Fields[1].LifePoints = enemyLife;
        _ai.OnNewTurn();
        _duel.Phase = DuelPhase.BattleStep;
        _ai.OnNewPhase();
        var attacker = Put(Doomking, L.MonsterZone);
        var support = Put(Fraulein, L.MonsterZone, 1);
        support.Position = (int)CardPosition.FaceUpDefence;
        var target = Put(opponent, L.MonsterZone, 0, 1);
        if (defense)
            target.Position = (int)CardPosition.FaceUpDefence;
        var battle = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
        battle.AttackableCards.Add(attacker);
        var action = _ai.OnSelectBattleCmd(battle);
        Check(action.Action == BattlePhaseAction.BattleAction.Attack, "Doomking can win this battle with available LP");
        _duel.Fields[0].BattlingMonster = attacker;
        _duel.Fields[1].BattlingMonster = _ai.OnSelectCard(new[] { target }, 1, 1, HintMsg.AttackTarget, false).Single();
        _duel.Phase = DuelPhase.DamageCal;
        _ai.OnNewPhase();
        bool boost = _ai.OnSelectEffectYn(support, Fraulein * 16 + 1);
        var numbers = Enumerable.Range(1, Math.Min(30, life / 100)).Select(n => n * 100).Reverse().ToArray();
        int cost = boost ? numbers[_ai.OnAnnounceNumber(numbers)] : 0;
        Check(cost == expected && cost < life,
            "Fraulein pays " + expected + " at " + life + " LP against " + target.Attack +
            (defense ? " ATK in defense" : " ATK") + " with " + enemyLife + " opposing LP, observed " + cost);
    }

    private static void FrauleinLimits()
    {
        const int DarkMagician = 46986414, BlueEyes = 89631139;
        foreach (int ours in new[] { 8000, 700 })
        {
            FrauleinPayment(DarkMagician, 500, ours, 200);
            FrauleinPayment(DarkMagician, 8000, ours, 0);
            FrauleinPayment(BlueEyes, 500, ours, ours == 700 ? 300 : 700);
            FrauleinPayment(BlueEyes, 8000, ours, 300);
        }
        FrauleinPayment(DarkMagician, 300, 8000, 0);
        FrauleinPayment(DarkMagician, 400, 8000, 100);
        FrauleinPayment(DarkMagician, 501, 8000, 300);
        FrauleinPayment(DarkMagician, 600, 8000, 300);
        FrauleinPayment(BlueEyes, 400, 700, 600);
        FrauleinPayment(BlueEyes, 500, 8000, 0, true);
        Start();
        _duel.Turn = 3;
        _duel.Fields[1].LifePoints = 500;
        _ai.OnNewTurn();
        _duel.Phase = DuelPhase.DamageCal;
        _ai.OnNewPhase();
        _duel.Fields[0].BattlingMonster = Put(Doomking, L.MonsterZone);
        var support = Put(Fraulein, L.MonsterZone, 1);
        Check(!_ai.OnSelectEffectYn(support, Fraulein * 16 + 1), "no Fraulein payment on a direct attack");
        _duel.Fields[1].BattlingMonster = Put(BlueEyes, L.MonsterZone, 0, 1);
        typeof(ClientCard).GetProperty("Disabled").SetValue(support, 1);
        Check(!_ai.OnSelectEffectYn(support, Fraulein * 16 + 1), "do not offer LP for disabled Fraulein");

        Start();
        _duel.Turn = 3;
        _duel.Fields[1].LifePoints = 500;
        _ai.OnNewTurn();
        _duel.Phase = DuelPhase.BattleStep;
        _ai.OnNewPhase();
        var attacker = Put(Doomking, L.MonsterZone);
        support = Put(Fraulein, L.MonsterZone, 1);
        support.Position = (int)CardPosition.FaceUpDefence;
        var expensive = Put(BlueEyes, L.MonsterZone, 0, 1);
        var cheap = Put(DarkMagician, L.MonsterZone, 1, 1);
        var battle = new BattlePhase { CanMainPhaseTwo = true };
        battle.AttackableCards.Add(attacker);
        var action = _ai.OnSelectBattleCmd(battle);
        Check(action.Action == BattlePhaseAction.BattleAction.Attack &&
            _ai.OnSelectCard(new[] { expensive, cheap }, 1, 1, HintMsg.AttackTarget, false).Single() == cheap,
            "choose the 200 LP finish over a 700 LP finish");
        _duel.Fields[0].BattlingMonster = attacker;
        _duel.Fields[1].BattlingMonster = cheap;
        _duel.Phase = DuelPhase.DamageCal;
        _ai.OnNewPhase();
        typeof(ClientCard).GetProperty("Attack").SetValue(cheap, 2800);
        Check(_ai.OnSelectEffectYn(support, Fraulein * 16 + 1) &&
            _ai.OnAnnounceNumber(new[] { 200, 300, 500, 700 }) == 2,
            "recalculate the finishing payment after an ATK increase during battle");

        Start();
        _duel.Turn = 3;
        _ai.OnNewTurn();
        _duel.Phase = DuelPhase.BattleStep;
        _ai.OnNewPhase();
        attacker = Put(Doomking, L.MonsterZone);
        Put(Fraulein, L.MonsterZone, 1).Position = (int)CardPosition.FaceUpDefence;
        var protectedMonster = Put(45349196, L.MonsterZone, 0, 1);
        attacker.RealPower = attacker.Attack;
        protectedMonster.RealPower = protectedMonster.Attack;
        Check(!_ai.Executor.OnPreBattleBetween(attacker, protectedMonster) || attacker.RealPower == attacker.Attack,
            "do not predict a Fraulein boost against Archfiend Black Skull Dragon");
    }

    private static object StateField(object instance, string name)
    {
        return instance.GetType().GetField(name).GetValue(instance);
    }

    private static object Capture(MainPhase menu)
    {
        return typeof(VampireExecutor).GetMethod("Capture", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(_ai.Executor, new object[] { menu });
    }

    private static object[] Expand(object state)
    {
        var method = typeof(VampireExecutor).GetMethod("Expand", BindingFlags.Static | BindingFlags.NonPublic);
        return ((System.Collections.IEnumerable)method.Invoke(null, new[] { state })).Cast<object>().ToArray();
    }

    private static object Resolve(object state, object action)
    {
        var method = typeof(VampireExecutor).GetMethod("Resolve", BindingFlags.Static | BindingFlags.NonPublic);
        return method.Invoke(null, new[] { state, action });
    }

    private static void RevivalTargets(int id, int source)
    {
        Start();
        _duel.IsNewRule = _duel.IsNewRule2020 = true;
        var grave = Draw(id);
        Move(grave, L.Grave);
        Move(Draw(Mezuki), L.MonsterZone);
        var card = Draw(source);
        var menu = Menu();
        if (source == Scarlet)
            menu.SummonableCards.Add(card);
        else
            Offer(menu, card, 2);
        object state = Capture(menu);
        if (source == Scarlet)
        {
            var summon = Expand(state).First(m => (int)StateField(m, "Source") == Scarlet);
            state = Resolve(state, summon);
        }
        var revival = Expand(state).FirstOrDefault(m => (int)StateField(m, "Source") == source &&
            (int)StateField(m, "Target") == id && (L)StateField(m, "TargetFrom") == L.Grave);
        Check((revival != null) == grave.IsMonster(),
            card.Name + (grave.IsMonster() ? " may revive " : " cannot revive ") + grave.Name);
        if (revival != null && id == Familiar)
        {
            var field = (System.Collections.IEnumerable)StateField(Resolve(state, revival), "Field");
            Check(field.Cast<object>().Any(b => (int)StateField(b, "Id") == Familiar),
                card.Name + " places the revived Familiar on the projected board");
        }
        _ai.OnSelectIdleCmd(menu);
        var pending = typeof(VampireExecutor).GetField("_pending", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(_ai.Executor);
        if (!grave.IsMonster())
            Check(pending == null || (int)StateField(StateField(pending, "First"), "Target") != id ||
                (L)StateField(StateField(pending, "First"), "TargetFrom") != L.Grave,
                "a payment card in the graveyard cannot become a committed revival target");
    }

    private static void SupportPayments()
    {
        foreach (int id in new[] { Domain, Desire, Domination })
        {
            Start();
            var servant = Draw(Familiar);
            Move(servant, L.Grave);
            var support = Draw(id);
            var menu = Menu();
            Offer(menu, servant, 3, Familiar * 16 + 1);
            var plan = Expand(Capture(menu));
            Check(plan.Any(m => (int)StateField(m, "Source") == Familiar && (int)StateField(m, "Pay") == id &&
                (L)StateField(m, "PayFrom") == L.Hand), "Familiar can pay " + support.Name + " from hand");
            var action = _ai.OnSelectIdleCmd(menu);
            Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 3,
                "use Familiar with a legal Vampire support card as its only payment");
            Link(servant, 1);
            Check(_ai.OnSelectCard(new[] { support }, 1, 1, HintMsg.ToGrave, false).Single() == support,
                "pay the offered support card before the revival");
        }
    }

    private static void DesireRoom()
    {
        Start();
        _duel.IsNewRule = _duel.IsNewRule2020 = true;
        var field = _duel.Fields[0];
        field.ExtraDeck.Remove(field.ExtraDeck.First(c => c.Id == Sucker));
        Put(Sucker, L.MonsterZone, 5);
        int zone = 0;
        foreach (int id in new[] { Ghost, Retainer, Mezuki, Uni, Bloom })
            Move(Draw(id), L.MonsterZone, zone++);
        Move(Draw(Familiar), L.Grave);
        var spell = Draw(Desire);
        var menu = Menu();
        Offer(menu, spell, 2);
        var revivals = Expand(Capture(menu)).Where(m => (int)StateField(m, "Source") == Desire &&
            (int)StateField(m, "Target") == Familiar && (L)StateField(m, "TargetFrom") == L.Grave).ToArray();
        Check(revivals.Length > 0 && revivals.All(m => (int)StateField(m, "PayZone") >= 0 &&
            (int)StateField(m, "PayZone") < 5), "Desire cannot make room for Familiar by sending Sucker from the Extra Monster Zone");
        Put(47355498, L.SpellZone, 5, 1);
        Check(!Expand(Capture(menu)).Any(m => (int)StateField(m, "Source") == Desire &&
            (L)StateField(m, "TargetFrom") == L.Grave), "Necrovalley prevents Desire's revival even with a main-zone payment");
    }

    private static void TributeRoom(int own, int available, bool fallback)
    {
        Start();
        _duel.IsNewRule = _duel.IsNewRule2020 = true;
        _duel.Turn = 3;
        _ai.OnNewTurn();
        var field = _duel.Fields[0];
        field.ExtraDeck.Remove(field.ExtraDeck.First(c => c.Id == Sucker));
        var sucker = Put(Sucker, L.MonsterZone, 5);
        var bodies = new System.Collections.Generic.List<ClientCard> { sucker };
        foreach (int id in new[] { Retainer, Familiar, Ghost, Mezuki, Uni }.Take(own))
        {
            var card = Draw(id);
            Move(card, L.MonsterZone, bodies.Count - 1);
            bodies.Add(card);
        }
        foreach (int id in new[] { Doomking, Voivode }.Take(available))
            bodies.Add(Put(id, L.MonsterZone, bodies.Count - own - 1, 1));
        foreach (var card in bodies)
            card.OpParam1 = 1;
        var voivode = Draw(Voivode);
        voivode.ActionIndex[0] = 4;
        var menu = Menu();
        menu.SummonableCards.Add(voivode);
        var action = _ai.OnSelectIdleCmd(menu);
        string label = own + " own main bodies and " + available + " opposing Zombies";
        Check(action.Action == MainPhaseAction.MainAction.Summon && action.Index == 4,
            "take the offered Voivode summon with " + label);
        var pending = typeof(VampireExecutor).GetField("_pending", BindingFlags.Instance | BindingFlags.NonPublic);
        Check(pending.GetValue(_ai.Executor) != null, "the live tribute request has a committed plan");
        if (fallback)
        {
            _ai.OnNewPhase();
            bodies.Reverse();
            Check(pending.GetValue(_ai.Executor) == null, "an expired plan cannot prescribe a fresh tribute offer");
        }
        var paid = _ai.OnSelectTribute(bodies, 2, 2, HintMsg.Tribute, false);
        int opposing = own == 5 ? 1 : available;
        Check(paid.Count == 2 && !paid.Contains(sucker) && paid.Count(c => c.Controller == 1) == opposing &&
            paid.Count(c => c.Controller == 0 && c.Sequence < 5) == 2 - opposing,
            (fallback ? "fallback" : "planned") + " tributes preserve Sucker and leave a main zone with " + label);
    }

    private static void A10()
    {
        FrauleinLimits();
        foreach (int id in new[] { Domain, Desire, Domination, Familiar })
        {
            RevivalTargets(id, Scarlet);
            RevivalTargets(id, Desire);
        }
        SupportPayments();
        DesireRoom();
        foreach (int own in new[] { 4, 5 })
            foreach (int opposing in new[] { 1, 2 })
            {
                TributeRoom(own, opposing, false);
                TributeRoom(own, opposing, true);
            }
    }

    private static void BattleSetup(int opposingLife)
    {
        Start();
        _duel.Turn = 3;
        _duel.Fields[1].LifePoints = opposingLife;
        _ai.OnNewTurn();
        _duel.Phase = DuelPhase.BattleStep;
        _ai.OnNewPhase();
    }

    private static BattlePhase AttackMenu(ClientCard attacker)
    {
        var battle = _duel.BattlePhase = new BattlePhase { CanMainPhaseTwo = true, CanEndPhase = true };
        attacker.ActionIndex[(int)BattlePhaseAction.BattleAction.Attack] = 0;
        battle.AttackableCards.Add(attacker);
        return battle;
    }

    private static void NaturalFinish(bool reverse, bool disabled)
    {
        BattleSetup(900);
        var attacker = Put(Doomking, L.MonsterZone);
        if (disabled)
        {
            var support = Put(Fraulein, L.MonsterZone, 1);
            support.Position = (int)CardPosition.FaceUpDefence;
            typeof(ClientCard).GetProperty("Disabled").SetValue(support, 1);
        }
        var warwolf = Put(69247929, L.MonsterZone, 0, 1); // Gene-Warped Warwolf
        var dragon = Put(11091375, L.MonsterZone, 1, 1); // Luster Dragon
        var targets = reverse ? new[] { dragon, warwolf } : new[] { warwolf, dragon };
        var attack = _ai.OnSelectBattleCmd(AttackMenu(attacker));
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack && attack.Index == 0,
            "Doomking can attack without a boost");
        Check(_ai.OnSelectCard(targets, 1, 1, HintMsg.AttackTarget, false).Single() == dragon,
            "Take the free 900 damage over 800 without a live Fraulein");
        _duel.Fields[0].BattlingMonster = attacker;
        attacker.Attacked = true;
        Check(_ai.OnSelectBattleReplay(), "A replay can continue the attack already declared");
        Check(_ai.OnSelectCard(targets, 1, 1, HintMsg.AttackTarget, true).Single() == dragon,
            "Keep the finishing defender on replay in either offer order");
        Check(_ai.OnSelectBattleReplay(), "Reconsider the remaining defender when Luster Dragon is removed");
        Check(_ai.OnSelectCard(new[] { warwolf }, 1, 1, HintMsg.AttackTarget, true).Single() == warwolf,
            "Use the sole legal defender when the original target is absent");
    }

    private static void RecheckDamage()
    {
        BattleSetup(300);
        _duel.Fields[0].LifePoints = 6000;
        var attacker = Put(Sheridan, L.MonsterZone);
        Put(Fraulein, L.Hand);
        var herz = Put(56364287, L.MonsterZone, 0, 1);
        var megafleet = Put(87116928, L.MonsterZone, 1, 1);
        var rampage = Put(84058253, L.MonsterZone, 2, 1);
        typeof(ClientCard).GetProperty("Attack").SetValue(megafleet, 2400);
        var attack = _ai.OnSelectBattleCmd(AttackMenu(attacker));
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack &&
            _ai.OnSelectCard(new[] { megafleet, rampage, herz }, 1, 1, HintMsg.AttackTarget, false).Single() == herz,
            "Sheridan prefers 2500 natural damage to a 200 hit requiring a later boost");

        BattleSetup(900);
        attacker = Put(Doomking, L.MonsterZone);
        var warwolf = Put(69247929, L.MonsterZone, 0, 1);
        var dragon = Put(11091375, L.MonsterZone, 1, 1);
        var defense = Put(Familiar, L.MonsterZone, 2, 1);
        defense.Position = (int)CardPosition.FaceUpDefence;
        _ai.Attack(attacker, warwolf);
        Check(_ai.OnSelectCard(new[] { warwolf, defense, dragon }, 1, 1, HintMsg.AttackTarget, true).Single() == dragon,
            "Replace a still-legal preference with an offered lethal attack-position target");
        _ai.Attack(attacker, warwolf);
        Check(_ai.OnSelectCard(new[] { defense, warwolf }, 1, 1, HintMsg.AttackTarget, true).Single() == warwolf,
            "Do not count battle damage through a defense-position monster");

        BattleSetup(900);
        attacker = Put(Doomking, L.MonsterZone);
        var support = Put(Fraulein, L.MonsterZone, 1);
        support.Position = (int)CardPosition.FaceUpDefence;
        warwolf = Put(69247929, L.MonsterZone, 0, 1);
        dragon = Put(11091375, L.MonsterZone, 1, 1);
        attack = _ai.OnSelectBattleCmd(AttackMenu(attacker));
        Check(attack.Action == BattlePhaseAction.BattleAction.Attack &&
            _ai.OnSelectCard(new[] { warwolf, dragon }, 1, 1, HintMsg.AttackTarget, false).Single() == dragon,
            "Choose natural lethal before a paid 100 LP finish");
        _duel.Fields[0].BattlingMonster = attacker;
        _duel.Fields[1].BattlingMonster = dragon;
        _duel.Phase = DuelPhase.DamageCal;
        _ai.OnNewPhase();
        Check(!_ai.OnSelectEffectYn(support, Fraulein * 16 + 1), "Keep all LP when damage is already lethal");
    }

    private static void MillAttack(bool negated, bool zombie)
    {
        Start();
        _duel.Turn = 3;
        _duel.Fields[1].LifePoints = 300;
        _ai.OnNewTurn();
        var uni = Put(Uni, L.MonsterZone, 1);
        Link(uni, 1);
        Solve(1, negated);
        Check(Flag("ZombieAttack") == !negated, "Only a resolved Uni-Zombie send imposes the attack restriction");
        _duel.Phase = DuelPhase.BattleStep;
        _ai.OnNewPhase();
        var attacker = Put(Beatrice, L.MonsterZone);
        if (zombie)
            typeof(ClientCard).GetProperty("Race").SetValue(attacker, (int)CardRace.Zombie);
        attacker.CanDirectAttack = true;
        bool legal = negated || zombie;
        var menu = AttackMenu(attacker);
        Check((_ai.OnSelectBattleCmd(menu).Action == BattlePhaseAction.BattleAction.Attack) == legal,
            "Recheck the current race before accepting a direct attack");
        _duel.Fields[0].BattlingMonster = attacker;
        Check(_ai.OnSelectBattleReplay() == legal, "Enforce Uni-Zombie on a direct replay");
        attacker.CanDirectAttack = false;
        var defender = Put(11091375, L.MonsterZone, 0, 1);
        Check((_ai.Executor.OnSelectAttackTarget(attacker, new[] { defender }) != null) == legal,
            "Apply the same restriction to a battle with a defender");
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args.Single());
        foreach (bool reverse in new[] { false, true })
        {
            NaturalFinish(reverse, false);
            NaturalFinish(reverse, true);
        }
        RecheckDamage();
        foreach (bool negated in new[] { false, true })
        {
            MillAttack(negated, false);
            MillAttack(negated, true);
        }
        GhostRoute();
        DomainRoute();
        WorldOpening();
        Interruptions();
        ZombieControl();
        ReplayUni();
        ReplayBanshee();
        RivalNormals();
        BattleAndStandby();
        GhostInterrupted();
        UniModes(true);
        UniModes(false);
        PaidDomain(true);
        PaidDomain(false);
        BloomRestriction(true);
        BloomRestriction(false);
        ServantSpace();
        PreserveGrantedSummon();
        A10();
        Console.WriteLine("Passed " + _checks + " Vampire synthetic checks");
    }
}
