// From a WindBot output directory in a Visual Studio Developer PowerShell:
// csc /langversion:6 /r:WindBot.exe /out:VampireChecks.exe <path-to-this-file>
// .\VampireChecks.exe <absolute-path-to-DeckWorkshop\Data\standard\cards.cdb>
// Synthetic observations only. The server supplies the legal offers in a duel.
using System;
using System.IO;
using System.Linq;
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
        Put(Grace, L.Hand);
        ClientCard retainer = Put(Retainer, L.Grave);
        Check(_ai.OnSelectEffectYn(retainer, Retainer * 16 + 1), "Retainer revival");
        Link(retainer, 1);
        Check(_ai.OnSelectCard(new[] { ghost, Card(Grace, L.Hand) }, 1, 1, HintMsg.ToGrave, false).Single().Id == Grace,
            "Retainer pays Grace before Ghost");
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

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args.Single());
        GhostRoute();
        DomainRoute();
        WorldOpening();
        Interruptions();
        ZombieControl();
        Console.WriteLine("Passed " + _checks + " Vampire synthetic checks");
    }
}
