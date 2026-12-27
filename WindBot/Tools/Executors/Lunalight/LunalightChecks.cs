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
using C = WindBot.Game.AI.Decks.LunalightExecutor.CardId;
using L = YGOSharp.OCGWrapper.Enums.CardLocation;

// Compile with a C# 6 compiler referencing the built WindBot.exe. Run next
// to the executable, Dialogs and Decks, passing the Standard cards.cdb path.
// These are synthetic dispatcher offers. The fixture does not emulate Lua.
internal sealed class LunalightChecks
{
    private static Deck _deck;
    private static int _passed;
    private readonly Duel _duel = new Duel();
    private readonly GameAI _ai;
    private readonly ClientField _own;

    public static void Main(string[] args)
    {
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        DecksManager.Init();
        _deck = Deck.Load("AI_Lunalight");
        Check(DecksManager.HasDeck("Lunalight") && _deck.Cards.Count == 40 && _deck.ExtraCards.Count == 15, "Packaging");
        new LunalightChecks().Openings();
        new LunalightChecks().SingleTriggerPrompts();
        new LunalightChecks().SingleTriggerGuards();
        new LunalightChecks().Fusions();
        new LunalightChecks().Interruption();
        new LunalightChecks().Defense();
        new LunalightChecks().Recovery();
        Extensions();
        Console.WriteLine("Passed " + _passed + " Lunalight dispatcher checks.");
    }

    private LunalightChecks()
    {
        _own = _duel.Fields[0];
        _own.Init(0, 0, 0);
        _own.SetInitialDeck(_deck.Cards);
        foreach (var card in _deck.ExtraCards)
            _own.ExtraDeck.Add(Card(card.Id, L.Extra));
        _duel.Fields[1].Init(0, 0, 1);
        _duel.Turn = 1;
        _duel.Phase = DuelPhase.Main1;
        _ai = new GameAI(new GameClient(new WindBotInfo { Deck = "Lunalight", Dialog = "default", Chat = false }), _duel);
        _ai.Executor = DecksManager.Instantiate(_ai, _duel);
        Check(_ai.Executor is LunalightExecutor, "Deck resolves to Lunalight");
    }

    private static ClientCard Card(int id, L location)
    {
        return new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack);
    }

    private static void Check(bool success, string test)
    {
        if (!success) throw new InvalidOperationException(test);
        ++_passed;
        Console.WriteLine("PASS " + test);
    }

    private void Link(ClientCard c, int effect = -1, bool solving = false)
    {
        _ai.OnChaining(c, c.Controller);
        _duel.CurrentChain.Add(c);
        _duel.CurrentChainInfo.Add(new ChainInfo(c, c.Controller, effect < 0 ? 0 : c.Id * 16 + effect));
        _duel.LastChainPlayer = c.Controller;
        if (solving) _duel.SolvingChainIndex = _duel.CurrentChain.Count;
    }

    private void End()
    {
        _ai.OnChainEnd();
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.NegatedChainIndexList.Clear();
        _duel.SolvingChainIndex = 0;
        _duel.LastChainPlayer = -1;
    }

    private ClientCard Pick(int hint, params ClientCard[] cards)
    {
        return _ai.OnSelectCard(cards, 1, 1, hint, false).Single();
    }

    private void SingleTriggerPrompts()
    {
        var gold = _own.MonsterZone[0] = Card(C.GoldLeo, L.MonsterZone);
        _ai.Executor.OnMove(gold, 0, (int)L.Hand, 0, (int)L.MonsterZone);
        Check(_ai.OnSelectEffectYn(gold, -1), "Accept the anonymous summon search");
        Check(!_ai.OnSelectEffectYn(gold, -1), "Do not repeat the search after the summon");
        var yellow = Card(C.Marten, L.Grave);
        _own.Graveyard.Add(yellow);
        _ai.Executor.OnMove(yellow, 0, (int)L.Hand, 0, (int)L.Grave);
        Check(!_ai.OnSelectEffectYn(gold, -1), "Do not recycle Marten");
        Check(_ai.OnSelectEffectYn(yellow, -1), "Use the lone Marten search");
        var hound = Card(C.Hound, L.Grave);
        _own.Graveyard.Add(hound);
        _ai.Executor.OnMove(hound, 0, (int)L.Deck, 0, (int)L.Grave);
        Check(!_ai.OnSelectEffectYn(gold, -1), "Do not recycle Hound");
        Check(_ai.OnSelectEffectYn(hound, -1), "Use the lone Hound trigger");
        Link(hound, -1, true);
        var chick = _own.MonsterZone[1] = Card(C.Chick, L.MonsterZone);
        _ai.Executor.OnMove(chick, 0, (int)L.Deck, 0, (int)L.MonsterZone);
        End();
        Check(!_ai.OnSelectEffectYn(hound, -1), "Observed summon consumes anonymous Hound trigger");
        var sheep = Card(C.Sheep, L.Grave);
        _own.Graveyard.Add(sheep);
        _ai.Executor.OnMove(sheep, 0, (int)L.Deck, 0, (int)L.Grave);
        Check(_ai.OnSelectEffectYn(gold, -1), "Recover Black Sheep on a lone prompt");
        var dancer = _own.MonsterZone[2] = Card(C.Dancer, L.MonsterZone);
        Check(_ai.OnSelectEffectYn(dancer, -1), "Search Perfume on a lone Fusion trigger");
        Check(_ai.OnSelectChain(new[] { dancer }, new[] { -1 }, new[] { false }) < 0,
            "Do not interpret an unrelated chain prompt as a Fusion trigger");
    }

    private void SingleTriggerGuards()
    {
        var hound = Card(C.Hound, L.Grave);
        var spell = Card(C.Poly, L.SpellZone);
        spell.Controller = 1;
        Link(spell);
        Check(!_ai.OnSelectEffectYn(hound, -1), "Unknown Hound response is not a summon");
        Check(_ai.OnSelectEffectYn(hound, C.Hound * 16 + 1), "Explicit Hound negate is distinct");
        End();
        var gold = _own.MonsterZone[0] = Card(C.GoldLeo, L.MonsterZone);
        _ai.Executor.OnMove(gold, 0, (int)L.Hand, 0, (int)L.MonsterZone);
        _own.Graveyard.Add(hound);
        _ai.Executor.OnMove(hound, 0, (int)L.Deck, 0, (int)L.Grave);
        Check(!_ai.OnSelectEffectYn(gold, -1), "Hound send closes a skipped Gold Leo summon");
        Check(!_ai.OnSelectEffectYn(Card(C.Marten, L.Hand), -1), "No generic Marten activation in hand");
        Check(!_ai.OnSelectEffectYn(Card(C.Dancer, L.Grave), -1), "No Perfume search in graveyard");
        var droll = Card(94145021, L.Hand);
        droll.Controller = 1;
        Link(droll, 0, true);
        _ai.OnChainSolved(1);
        End();
        _ai.Executor.OnMove(gold, 0, (int)L.Deck, 0, (int)L.MonsterZone);
        Check(!_ai.OnSelectEffectYn(gold, -1), "Respect Droll on Gold Leo");
        Check(!_ai.OnSelectEffectYn(Card(C.Marten, L.Grave), -1), "Respect Droll on Marten");
        Check(!_ai.OnSelectEffectYn(Card(C.Dancer, L.MonsterZone), -1), "Respect Droll on Perfume Dancer");
    }

    private void Openings()
    {
        var gold = _own.MonsterZone[0] = Card(C.GoldLeo, L.MonsterZone);
        var yellow = Card(C.Marten, L.Deck);
        var hound = Card(C.Hound, L.Deck);
        var chick = Card(C.Chick, L.Deck);
        var masq = Card(C.Masquerade, L.Deck);
        Link(gold, 0, true);
        Check(Pick(HintMsg.AddToHand, hound, chick, yellow) == yellow, "Leo finds Marten");
        yellow.Location = L.Hand;
        Check(Pick(HintMsg.Discard, Card(C.Poly, L.Hand), yellow) == yellow, "Discard as effect");
        End();
        yellow.Location = L.Grave;
        _own.Graveyard.Add(yellow);
        Check(!_ai.OnSelectEffectYn(gold, C.GoldLeo * 16 + 1), "Save Leo recovery");
        Link(yellow, 1, true);
        Check(Pick(HintMsg.AddToHand, Card(C.Fusion, L.Deck), masq) == masq, "Marten finds Masquerade");
        End();
        _own.SpellZone[2] = masq;
        masq.Location = L.SpellZone;
        Link(masq, 0, true);
        Check(Pick(HintMsg.ToGrave, chick, hound) == hound, "Masquerade sends Hound");
        End();
        hound.Location = L.Grave;
        _own.Graveyard.Add(hound);
        Link(hound, 0, true);
        Check(Pick(HintMsg.SpSummon, Card(C.GoldLeo, L.Deck), chick) == chick, "Hound calls Chick");
        End();
        chick.Location = L.MonsterZone;
        _own.MonsterZone[1] = chick;
        Link(chick, 0);
        var sheep = Card(C.Sheep, L.Deck);
        Check(Pick(HintMsg.ToGrave, Card(C.LeoDancer, L.Extra), sheep) == sheep, "Chick pays Sheep");
        End();
        sheep.Location = L.Grave;
        _own.Graveyard.Add(sheep);
        Check(_ai.OnSelectEffectYn(gold, C.GoldLeo * 16 + 1), "Now recover Sheep");
        sheep.Location = L.Hand;
        _own.Graveyard.Remove(sheep);
        var main = _duel.MainPhase;
        for (int i = 0; i < 2; i++)
        {
            main.ActivableCards.Add(sheep);
            main.ActivableDescs.Add(C.Sheep * 16 + i);
            main.ActivableIndexes.Add(i);
        }
        var a = _ai.OnSelectIdleCmd(main);
        Check(a.Action == MainPhaseAction.MainAction.Activate && a.Index == 1, "Sheep chooses search over recovery");
    }

    private void Fusions()
    {
        var poly = Card(C.Poly, L.SpellZone);
        var chick = _own.MonsterZone[0] = Card(C.Chick, L.MonsterZone);
        var gold = _own.MonsterZone[1] = Card(C.GoldLeo, L.MonsterZone);
        var masq = _own.SpellZone[2] = Card(C.Masquerade, L.SpellZone);
        var dancer = Card(C.Dancer, L.Extra);
        var liger = Card(C.Liger, L.Extra);
        Link(poly, -1, true);
        Check(Pick(HintMsg.SpSummon, Card(C.Sabre, L.Extra), dancer) == dancer, "Open on Perfume Dancer");
        Check(Pick(HintMsg.FusionMaterial, Card(C.Tiger, L.Hand), gold, chick) == chick, "Field Chick first");
        End();
        _own.MonsterZone[0] = _own.MonsterZone[1] = null;
        poly.Location = gold.Location = chick.Location = L.Grave;
        foreach (var c in new[] { poly, gold, chick }) _own.Graveyard.Add(c);
        Check(!_ai.OnSelectEffectYn(chick, C.Chick * 16 + 1), "Leave first Polymerization to Masquerade");
        Link(masq, -1, true);
        _own.Graveyard.Remove(poly);
        poly.Location = L.Hand;
        _own.Hand.Add(poly);
        _ai.Executor.OnMove(poly, 0, (int)L.Grave, 0, (int)L.Hand);
        Check(!_ai.OnSelectYesNo(C.Masquerade * 16 + 2), "Keep last Polymerization");
        var spare = Card(C.Tenki, L.Hand);
        _own.Hand.Add(spare);
        Check(_ai.OnSelectYesNo(C.Masquerade * 16 + 2), "Pay spare for grave fusion");
        Check(Pick(HintMsg.Discard, poly, spare) == spare, "Preserve the Fusion Spell");
        _own.Hand.Remove(spare);
        spare.Location = L.Grave;
        _own.Graveyard.Add(spare);
        _ai.OnMove(spare, 0, (int)L.Hand, 0, (int)L.Grave);
        _ai.OnChainSolved(1);
        End();
        _own.Graveyard.Remove(chick);
        _own.Graveyard.Remove(gold);
        chick.Location = gold.Location = dancer.Location = L.MonsterZone;
        _own.MonsterZone[0] = dancer;
        _own.MonsterZone[1] = chick;
        _own.MonsterZone[2] = gold;
        var sheep = _own.MonsterZone[3] = Card(C.Sheep, L.MonsterZone);
        Link(chick, 0);
        var leo = Card(C.LeoDancer, L.Grave);
        _own.Graveyard.Add(leo);
        _ai.Executor.OnMove(leo, 0, (int)L.Extra, 0, (int)L.Grave);
        _duel.SolvingChainIndex = 1;
        _ai.OnChainSolved(1);
        End();
        Check(_ai.OnSelectEffectYn(poly, -1), "First Liger available");
        Link(poly, -1, true);
        Check(Pick(HintMsg.SpSummon, Card(C.Sabre, L.Extra), liger) == liger, "Choose Liger");
        var hound = Card(C.Hound, L.Grave);
        var group = _ai.OnSelectCard(new[] { leo, hound, dancer, sheep, chick, gold }, 4, 4, HintMsg.FusionMaterial, false);
        Check(group.Distinct().Count() == 4 && group.All(c => c.Location == L.MonsterZone), "Save grave materials");
        End();
        Array.Clear(_own.MonsterZone, 0, 7);
        _own.MonsterZone[0] = liger;
        liger.Location = L.MonsterZone;
        _ai.Executor.OnMove(liger, 0, (int)L.Extra, 0, (int)L.MonsterZone);
        foreach (var c in new[] { chick, dancer, sheep, gold, poly, hound })
        {
            c.Location = L.Grave;
            _own.Graveyard.Add(c);
        }
        _own.Hand.Remove(poly);
        Check(_ai.OnSelectEffectYn(chick, C.Chick * 16 + 1), "Chick recovers the next Polymerization");
        var tiger = _own.SpellZone[0] = Card(C.Tiger, L.SpellZone);
        var yellow = Card(C.Marten, L.Grave);
        Check(_ai.OnSelectEffectYn(yellow, C.Marten * 16), "Reset Tiger only after first Liger");
        Link(yellow, 0);
        Check(Pick(HintMsg.ReturnToHand, masq, liger, tiger) == tiger, "Reset Tiger, preserve Liger");
        End();
        _own.MonsterZone[1] = yellow;
        yellow.Location = L.MonsterZone;
        Check(_ai.OnSelectEffectYn(tiger, 0), "Tiger can revive after first Liger");
        Link(tiger);
        Check(Pick(HintMsg.SpSummon, gold, sheep, chick) == chick, "Revive Chick for Granite");
        End();
        var granite = Card(C.Granite, L.MonsterZone);
        Check(!_ai.OnSelectEffectYn(granite, C.Granite * 16 + 1), "Keep Nibiru in hand");
        Check(_ai.OnSelectEffectYn(granite, C.Granite * 16), "Search Nibiru");
        Link(granite, 0);
        Check(Pick(HintMsg.RemoveXyz, Card(C.Marten, L.Overlay), Card(C.Chick, L.Overlay)).Id == C.Chick, "Detach Chick");
        End();
        _own.Graveyard.Remove(poly);
        _own.Hand.Add(poly);
        poly.Location = L.Hand;
        Check(_ai.OnSelectEffectYn(poly, -1), "Second Liger available via graveyard");
        Link(poly, -1, true);
        var second = Card(C.Liger, L.Extra);
        Check(Pick(HintMsg.SpSummon, dancer, second) == second, "Choose second Liger");
        group = _ai.OnSelectCard(new[] { liger, hound, sheep, chick, leo, dancer, gold }, 4, 4, HintMsg.FusionMaterial, false);
        Check(group.Contains(leo) && !group.Contains(liger) && !group.Contains(hound) && !group.Contains(dancer), "Keep Hound and its negate cost");
        End();
        _ai.Executor.OnNewTurn();
        Check(!_ai.OnSelectEffectYn(poly, -1), "Graveyard permission expires");
    }

    private void Interruption()
    {
        Link(Card(C.Burial, L.SpellZone), -1, true);
        var marten = Card(C.Marten, L.Deck);
        var dog = Card(C.Hound, L.Deck);
        Check(Pick(HintMsg.ToGrave, dog, marten) == marten, "Burial opens on Marten");
        End();
        var ash = Card(14558127, L.Grave);
        ash.Controller = 1;
        Link(Card(C.Masquerade, L.SpellZone), 0);
        Link(ash);
        _duel.NegatedChainIndexList.Add(1);
        _duel.SolvingChainIndex = 1;
        _ai.OnChainSolved(1);
        End();
        dog.Location = L.Grave;
        Check(!_ai.OnSelectEffectYn(Card(C.Masquerade, L.SpellZone), C.Masquerade * 16), "Ash stops this mill");
        Check(_ai.OnSelectEffectYn(Card(C.Sheep, L.Hand), C.Sheep * 16 + 1), "Use Sheep after Ash");
        Link(Card(C.Poly, L.SpellZone));
        Check(!_ai.OnSelectEffectYn(dog, C.Hound * 16 + 1), "Do not negate own card");
        End();
        Check(!_ai.HaveSelectedCards(), "Rejected action leaves no selection");
        Link(dog, 0);
        Link(ash);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(C.Chick, L.Deck), Card(C.GoldLeo, L.Deck)).Id == C.GoldLeo,
            "Masquerade starter uses resolving Hound link");
        _ai.OnChainSolved(1);
        End();
        Check(!_ai.OnSelectEffectYn(dog, C.Hound * 16), "Used trigger rejected");
        _ai.Executor.OnNewTurn();
        Check(_ai.OnSelectEffectYn(dog, C.Hound * 16), "Hound trigger resets");
        var droll = Card(94145021, L.Hand);
        droll.Controller = 1;
        Link(droll, 0, true);
        _ai.OnChainSolved(1);
        End();
        Check(!_ai.OnSelectEffectYn(Card(C.Sheep, L.Hand), C.Sheep * 16 + 1), "Droll blocks search");
        var chick = _own.MonsterZone[0] = Card(C.Chick, L.MonsterZone);
        typeof(ClientCard).GetProperty("Disabled").SetValue(chick, 1);
        Check(_ai.OnSelectEffectYn(chick, C.Chick * 16), "Disabled Chick can pay a useful cost");
        Link(chick, 0);
        Check(Pick(HintMsg.ToGrave, Card(C.Sheep, L.Deck), Card(C.LeoDancer, L.Extra)).Id == C.LeoDancer,
            "Mill Leo Dancer despite disable");
        End();
        _ai.Executor.OnNewTurn();
        Check(_ai.OnSelectEffectYn(Card(C.Sheep, L.Hand), C.Sheep * 16 + 1), "Search unlocks next turn");
        Check(_ai.Executor.OnSelectPlace(C.Tiger, 0, L.SpellZone, 0x14) == 0x10, "Use offered scale zone");
    }

    private void Defense()
    {
        _duel.Player = 1;
        var enemy = _duel.Fields[1];
        var spell = enemy.SpellZone[2] = Card(81439173, L.SpellZone);
        spell.Controller = 1;
        var hound = Card(C.Hound, L.Grave);
        var dancer = Card(C.Dancer, L.Grave);
        _own.Graveyard.Add(hound);
        _own.Graveyard.Add(dancer);
        Link(spell);
        Check(_ai.OnSelectEffectYn(hound, C.Hound * 16 + 1), "Hound responds to opponent");
        Link(hound, 1);
        Check(Pick(HintMsg.Remove, Card(C.LeoDancer, L.Grave), dancer) == dancer, "Preserve Leo Dancer as material");
        End();
        var liger = _own.MonsterZone[0] = Card(C.Liger, L.MonsterZone);
        var first = enemy.MonsterZone[0] = Card(0, L.MonsterZone);
        first.Controller = 1;
        first.IsSpecialSummoned = true;
        Check(!_ai.OnSelectEffectYn(liger, C.Liger * 16 + 2), "Hold sweep against lone opening body");
        var second = enemy.MonsterZone[1] = Card(0, L.MonsterZone);
        second.Controller = 1;
        second.IsSpecialSummoned = true;
        Check(_ai.OnSelectEffectYn(liger, C.Liger * 16 + 2), "Sweep multiple summons");
        Link(liger, 2);
        Check(Pick(HintMsg.ToGrave, Card(C.Liger, L.Extra), Card(C.Sabre, L.Extra)).Id == C.Sabre,
            "Load Sabre as Liger cost");
        Check(!_ai.OnSelectEffectYn(Card(C.Liger, L.MonsterZone), C.Liger * 16 + 2), "Do not double-sweep");
        Check(!_ai.OnSelectEffectYn(Card(C.Nibiru, L.Hand), C.Nibiru * 16), "Avoid Nibiru during sweep");
        End();
        Check(_ai.OnSelectEffectYn(Card(C.Nibiru, L.Hand), C.Nibiru * 16), "Nibiru protects surviving Liger");
        _duel.Player = 0;
        _duel.Turn = 3;
        Check(_ai.OnSelectEffectYn(Card(C.Sabre, L.Grave), C.Sabre * 16), "Use Sabre before attacking");
    }

    private void Recovery()
    {
        var gold = Card(C.GoldLeo, L.Deck);
        var chick = Card(C.Chick, L.Deck);
        var tiger = Card(C.Tiger, L.Deck);
        Link(Card(C.Tenki, L.SpellZone), -1, true);
        Check(Pick(HintMsg.AddToHand, chick, gold, tiger) == gold, "Tenki finds starter");
        End();
        Link(Card(C.Hound, L.Grave), 0, true);
        _ai.OnChainSolved(1);
        End();
        gold.Location = L.MonsterZone;
        _own.MonsterZone[0] = gold;
        Link(gold, 0, true);
        Check(Pick(HintMsg.AddToHand, Card(C.Marten, L.Deck), chick) == chick, "Leo finds Chick after Hound");
        chick.Location = L.Hand;
        Check(Pick(HintMsg.Discard, chick, Card(C.Tenki, L.Hand)).Id == C.Tenki, "Keep Chick for normal summon");
        End();
        _own.MonsterZone[0] = null;
        gold.Location = L.Grave;
        chick.Location = L.Grave;
        _own.Graveyard.Add(gold);
        _own.Graveyard.Add(chick);
        var perfume = Card(C.Perfume, L.SpellZone);
        Link(perfume, 0);
        Check(Pick(HintMsg.SpSummon, gold, chick) == chick, "Perfume revives unnegated Chick");
        End();
        perfume.Location = L.Grave;
        Link(perfume, 1);
        Check(Pick(HintMsg.Discard, Card(C.Poly, L.Hand), Card(C.Tenki, L.Hand)).Id == C.Tenki,
            "Perfume pays spare instead of Polymerization");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(C.Wolf, L.Deck), tiger) == tiger, "Perfume finds Tiger");
        End();
        tiger.Location = L.SpellZone;
        _own.SpellZone[0] = tiger;
        var dancer = _own.MonsterZone[0] = Card(C.Dancer, L.MonsterZone);
        Check(_ai.OnSelectEffectYn(dancer, -1), "Dancer resets scale");
        Link(dancer);
        Check(Pick(HintMsg.Select, Card(C.Masquerade, L.SpellZone), tiger) == tiger, "Dancer returns Tiger");
        _duel.SolvingChainIndex = 1;
        tiger.Location = L.Hand;
        _own.Hand.Add(tiger);
        _own.SpellZone[0] = null;
        Check(!_ai.OnSelectYesNo(C.Dancer * 16 + 3), "Do not summon Tiger from hand");
        End();
        _own.MonsterZone[0] = null;
        _own.Graveyard.Add(Card(C.LeoDancer, L.Grave));
        _own.Graveyard.Add(Card(C.Sheep, L.Grave));
        var wolf = Card(C.Wolf, L.SpellZone);
        Check(_ai.OnSelectEffectYn(wolf, 0), "Wolf can fuse from graveyard without Masquerade");
        Link(wolf, -1, true);
        Check(Pick(HintMsg.SpSummon, Card(C.Sabre, L.Extra), Card(C.Liger, L.Extra)).Id == C.Liger,
            "Wolf prioritizes Liger");
        End();
        Deploy(C.Dancer, 1, L.Extra);
        _own.Hand.Clear();
        _own.Hand.Add(Card(C.Hound, L.Hand));
        _own.Hand.Add(Card(C.Sheep, L.Hand));
        var fusion = Card(C.Fusion, L.SpellZone);
        Link(fusion, -1, true);
        Check(Pick(HintMsg.SpSummon, Card(C.Sabre, L.Extra), Card(C.LeoDancer, L.Extra)).Id == C.LeoDancer,
            "Lunalight Fusion can use Panther for Leo Dancer");
        Check(Pick(HintMsg.FusionMaterial, Card(C.LeoDancer, L.Extra), Card(C.Panther, L.Extra)).Id == C.Panther,
            "Take the offered named material");
        End();
    }

    private static void Extensions()
    {
        int failures = 0;
        var tests = new Action<LunalightChecks>[]
        {
            f => f.ChickCopy(false), f => f.ChickCopy(true),
            f => f.ExtraMaterial(L.Extra), f => f.ExtraMaterial(L.Grave), f => f.ExtraMaterial((L)0),
            f => f.HoundLock("move"), f => f.HoundLock("flip"), f => f.HoundLock("control"),
            f => f.HoundLock("negated"), f => f.ScaleReset(), f => f.DrollPerfume(),
            f => f.LanceaWolf(false), f => f.LanceaWolf(true),
            f => f.ChickBridge(), f => f.ChickPerfume(false), f => f.ChickPerfume(true),
            f => f.TigerNegation(), f => f.DoubleStrike()
        };
        foreach (var test in tests)
        {
            try
            {
                test(new LunalightChecks());
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAIL " + ex);
                ++failures;
            }
        }
        if (failures != 0) throw new InvalidOperationException("Failed Lunalight scenarios " + failures);
    }

    private void Hold(params int[] ids)
    {
        _own.LifePoints = _duel.Fields[1].LifePoints = 8000;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        foreach (int id in ids)
            _own.Hand.Add(new ClientCard(id, L.Hand, _own.Hand.Count, (int)CardPosition.FaceDownDefence));
    }

    private ClientCard Deploy(int id, int controller, L from, int sequence = 0)
    {
        var card = Card(id, L.MonsterZone);
        card.Controller = controller;
        card.Sequence = sequence;
        card.LastLocation = from;
        _duel.Fields[controller].MonsterZone[sequence] = card;
        if (from != 0) _ai.OnMove(card, controller, (int)from, controller, (int)L.MonsterZone);
        _duel.LastSummonedCards.Clear();
        if (from != L.Hand) _ai.CleanSelectMaterials();
        _duel.SummoningCards.Add(card);
        _duel.LastSummonPlayer = controller;
        if (from == L.Hand) _ai.OnSummoning();
        else _ai.OnSpSummoning();
        _duel.LastSummonedCards.Add(card);
        if (from != L.Hand)
        {
            card.IsSpecialSummoned = true;
            _ai.OnSpSummoned();
        }
        _duel.SummoningCards.Clear();
        return card;
    }

    private void Finish(bool negated = false)
    {
        _duel.SolvingChainIndex = 1;
        if (negated) _duel.NegatedChainIndexList.Add(1);
        _ai.OnChainSolved(1);
        End();
    }

    // Negative capability checks avoid issuing offers the engine would never make.
    private int Forecast(int id)
    {
        var method = typeof(LunalightExecutor).GetMethod("ForecastFusion",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        return (int)method.Invoke(_ai.Executor, new object[] { id });
    }

    private void ExtraMaterial(L from)
    {
        Hold(C.Hound, C.Sheep);
        Deploy(C.Dancer, 1, from);
        Check(Forecast(C.Fusion) == (from == L.Extra ? C.LeoDancer : C.Dancer),
            "Use one Extra material only against a confirmed Extra summon from " + from);
        if (from != L.Extra) return;
        _own.Hand.Add(Card(C.Marten, L.Hand));
        Check(Forecast(C.Fusion) == C.Liger, "The fourth material can be Leo Dancer from Extra");
        var fusion = Card(C.Fusion, L.SpellZone);
        Link(fusion, -1, true);
        Check(Pick(HintMsg.SpSummon, Card(C.LeoDancer, L.Extra), Card(C.Liger, L.Extra)).Id == C.Liger,
            "Take the offered Liger with exactly three ordinary materials");
        Check(Pick(HintMsg.FusionMaterial, Card(C.LeoDancer, L.Extra), _own.Hand[0]).Id == C.LeoDancer,
            "Use Leo Dancer as the single Extra material");
        End();
    }

    private void HoundLock(string release)
    {
        Hold();
        var hound = Card(C.Hound, L.Grave);
        _own.Graveyard.Add(hound);
        Link(hound, 0, true);
        ClientCard body = release == "negated" ? null : Deploy(C.Chick, 0, L.Deck);
        Finish(body == null);
        var field = typeof(LunalightExecutor).GetField("_houndBody",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Check(field != null && field.GetValue(_ai.Executor) == body,
            "Hound tracks the actual body before " + release);
        if (body == null) return;
        ++_duel.Turn;
        _duel.Player = 1;
        _ai.OnNewTurn();
        Check(field.GetValue(_ai.Executor) == body, "Hound remains across turns before " + release);
        if (release == "flip")
        {
            int before = body.Position;
            body.Position = (int)CardPosition.FaceDownDefence;
            _ai.OnPosChange(body, before, body.Position);
        }
        else
        {
            _own.MonsterZone[0] = null;
            if (release == "control")
            {
                body.Controller = 1;
                _duel.Fields[1].MonsterZone[0] = body;
            }
            else
            {
                body.Location = L.Grave;
                _own.Graveyard.Add(body);
            }
            _ai.OnMove(body, 0, (int)L.MonsterZone, body.Controller, (int)body.Location);
        }
        Check(field.GetValue(_ai.Executor) == null, "Hound releases the tracked body on " + release);
    }

    private void ChickCopy(bool negated)
    {
        Hold(C.Hound, C.Sheep, C.Marten, C.Poly);
        var chick = Deploy(C.Chick, 0, L.Hand);
        Check(_ai.OnSelectEffectYn(chick, C.Chick * 16), "Accept the offered Chick copy");
        var leo = _own.ExtraDeck.First(c => c.Id == C.LeoDancer);
        Check(Pick(HintMsg.ToGrave, leo, Card(C.Panther, L.Extra)) == leo, "Choose the actual Leo Dancer copy cost");
        _own.ExtraDeck.Remove(leo);
        leo.LastLocation = L.Extra;
        leo.Location = L.Grave;
        _own.Graveyard.Add(leo);
        // The observed client reports CHAINING before the paid card changes location.
        Link(chick, 0);
        _ai.OnMove(leo, 0, (int)L.Extra, 0, (int)L.Grave);
        Finish(negated);
        Check(_own.Graveyard.Contains(leo), "Keep the paid Extra cost after resolution");
        Check((Forecast(C.Poly) == C.Liger) == !negated, "Chick name follows successful resolution, negated=" + negated);
        int before = chick.Position;
        chick.Position = (int)CardPosition.FaceDownDefence;
        _ai.OnPosChange(chick, before, chick.Position);
        chick.Position = before;
        _ai.OnPosChange(chick, (int)CardPosition.FaceDownDefence, before);
        Check(Forecast(C.Poly) != C.Liger, "Chick loses its copied name after flipping down");
    }

    private void ScaleReset()
    {
        Hold();
        var tiger = _own.SpellZone[0] = Card(C.Tiger, L.SpellZone);
        _own.Graveyard.Add(Card(C.Chick, L.Grave));
        _own.Graveyard.Add(Card(C.Sheep, L.Grave));
        Check(_ai.OnSelectEffectYn(tiger, C.Tiger * 16), "Use a fresh Tiger scale");
        Link(tiger, 0, true);
        _own.Graveyard.RemoveAt(0);
        Deploy(C.Chick, 0, L.Grave);
        Finish();
        var spent = typeof(LunalightExecutor).GetField("_usedScales",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Check(spent != null && ((HashSet<ClientCard>)spent.GetValue(_ai.Executor)).Contains(tiger),
            "Count the activated Tiger scale once");
        _own.SpellZone[0] = null;
        _own.Hand.Add(tiger);
        tiger.Location = L.Hand;
        _ai.OnMove(tiger, 0, (int)L.SpellZone, 0, (int)L.Hand);
        _own.Hand.Remove(tiger);
        _own.SpellZone[4] = tiger;
        tiger.Sequence = 4;
        tiger.Location = L.SpellZone;
        _ai.OnMove(tiger, 0, (int)L.Hand, 0, (int)L.SpellZone);
        Check(!((HashSet<ClientCard>)spent.GetValue(_ai.Executor)).Contains(tiger),
            "Returning the same scale to hand resets the soft once per turn");
        Check(_ai.OnSelectEffectYn(tiger, C.Tiger * 16), "An offered replay can now revive Sheep");
        Check(_ai.Executor.OnSelectPlace(C.Wolf, 0, L.SpellZone, 0x09) == 1, "Place Wolf in the free scale");
        Check((_ai.Executor.OnSelectPlace(C.Poly, 0, L.SpellZone, 0x1f) & 0x11) == 0,
            "Keep both outer zones available for Pendulum scales");
    }

    private void DrollPerfume()
    {
        Hold(C.Perfume, C.AshBlossomJoyousSpring);
        var chick = Card(C.Chick, L.Grave);
        _own.Graveyard.Add(chick);
        var droll = Card(94145021, L.Hand);
        droll.Controller = 1;
        Link(droll, 0);
        Finish();
        var perfume = _own.Hand[0];
        var menu = _duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.ActivableCards.Add(perfume);
        menu.ActivableDescs.Add(0);
        menu.ActivableIndexes.Add(0);
        Check(_ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
            "Resolved Droll still allows the targeted Perfume revival");
        _own.Hand.Remove(perfume);
        perfume.Location = L.SpellZone;
        _own.SpellZone[1] = perfume;
        Check(Pick(HintMsg.SpSummon, chick) == chick, "Take the actual Perfume revival target");
        Link(perfume, 0, true);
        _own.Graveyard.Remove(chick);
        Deploy(C.Chick, 0, L.Grave);
        Finish();
        _own.SpellZone[1] = null;
        perfume.Location = L.Grave;
        _own.Graveyard.Add(perfume);
        _ai.OnMove(perfume, 0, (int)L.SpellZone, 0, (int)L.Grave);
        Check(!_ai.OnSelectEffectYn(perfume, C.Perfume * 16 + 1), "Droll prevents the subsequent Perfume search");
    }

    private void LanceaWolf(bool negated)
    {
        Hold();
        var lancea = Card(34267821, L.Hand);
        lancea.Controller = 1;
        Link(lancea, 1);
        Finish(negated);
        var wolf = _own.SpellZone[0] = Card(C.Wolf, L.SpellZone);
        foreach (var id in new[] { C.LeoDancer, C.Marten, C.Sheep, C.Chick })
            _own.Graveyard.Add(Card(id, L.Grave));
        Check(Forecast(C.Wolf) == (negated ? C.Liger : 0), "Wolf needs legal banish materials, Lancea negated=" + negated);
        if (!negated)
        {
            _duel.Turn = 3;
            _ai.OnNewTurn();
            Check(Forecast(C.Wolf) == C.Liger, "Wolf can use the same material after the turn expires");
        }
        Check(_ai.OnSelectEffectYn(wolf, 0), "Take Wolf with the banish restriction absent");
    }

    private void TigerNegation()
    {
        Hold();
        var tiger = _own.SpellZone[0] = Card(C.Tiger, L.SpellZone);
        Link(tiger, 0, true);
        var gold = Deploy(C.GoldLeo, 0, L.Grave);
        typeof(ClientCard).GetProperty("Disabled").SetValue(gold, 1);
        Finish();
        Check(!_ai.OnSelectEffectYn(gold, C.GoldLeo * 16),
            "Do not credit a search from a Gold Leo negated by Tiger");
    }

    private void ChickBridge()
    {
        Hold(C.Poly, C.AshBlossomJoyousSpring, C.InfiniteImpermanence, C.CalledByTheGrave);
        _own.Graveyard.Add(Card(C.Sheep, L.Grave));
        var chick = Deploy(C.Chick, 0, L.Hand);
        var menu = _duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.ActivableCards.Add(chick);
        menu.ActivableDescs.Add(C.Chick * 16);
        menu.ActivableIndexes.Add(0);
        Check(_ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
            "Use Chick after Sheep searched Polymerization");
        var selected = Pick(HintMsg.ToGrave, Card(C.LeoDancer, L.Extra), Card(C.Marten, L.Deck),
            Card(C.Hound, L.Deck), Card(C.GoldLeo, L.Deck));
        Check(selected.Id == C.Marten, "Send Marten to return Chick for the Perfume Dancer line");
    }

    private void DoubleStrike()
    {
        _duel.Turn = 3;
        Hold();
        var liger = Deploy(C.Liger, 0, L.Extra);
        typeof(ClientCard).GetProperty("Attack").SetValue(liger, 3800);
        _duel.Fields[1].LifePoints = 7600;
        liger.CanDirectAttack = true;
        for (int strike = 1; strike <= 2; strike++)
        {
            _duel.Phase = DuelPhase.BattleStep;
            _ai.OnNewPhase();
            var menu = new BattlePhase { CanEndPhase = true, CanMainPhaseTwo = true };
            menu.AttackableCards.Add(liger);
            Check(_ai.OnSelectBattleCmd(menu).Action == BattlePhaseAction.BattleAction.Attack,
                "Take legal direct attack number " + strike);
            liger.Attacked = true;
            _duel.Fields[1].LifePoints -= liger.Attack;
        }
        Check(_duel.Fields[1].LifePoints == 0, "Both offered Liger attacks cover the public life total");
    }


    private void ChickPerfume(bool negated)
    {
        Hold(C.Perfume, C.AshBlossomJoyousSpring, C.InfiniteImpermanence, C.CalledByTheGrave);
        var perfume = _own.Hand[0];
        var decoy = Card(C.Hound, L.Grave);
        if (negated) _own.Graveyard.Add(decoy);
        var chick = Deploy(C.Chick, 0, L.Hand);
        var menu = _duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.SpellSetableCards.Add(perfume);
        menu.SpellSetableCards.Add(_own.Hand[2]);
        menu.SpellSetableCards.Add(_own.Hand[3]);
        menu.ActivableCards.Add(chick);
        menu.ActivableDescs.Add(C.Chick * 16);
        menu.ActivableIndexes.Add(0);
        Check(_ai.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.Activate,
            "Start Chick with Perfume before the revival, negated=" + negated);
        var ids = new[] { C.Sheep, C.Sheep, C.Tiger, C.Tiger, C.Hound, C.Hound, C.Marten, C.Marten,
            C.Bird, C.GoldLeo, C.GoldLeo, C.GoldLeo, C.Wolf };
        var remaining = ids.ToList();
        if (negated) remaining.Remove(C.Hound);
        var costs = remaining.Select(id => Card(id, L.Deck))
            .Concat(_own.ExtraDeck.Where(c => c.Id != C.Granite)).ToArray();
        var gold = Pick(HintMsg.ToGrave, costs);
        Check(gold.Id == C.GoldLeo && gold.Location == L.Deck,
            "Send Gold Leo for a live Perfume revival before spending the search");
        gold.Location = L.Grave;
        gold.LastLocation = L.Deck;
        _own.Graveyard.Add(gold);
        _ai.OnMove(gold, 0, (int)L.Deck, 0, (int)L.Grave);
        Link(chick, 0);
        Finish(negated);
        _ai.CleanSelectMaterials();
        menu = _duel.MainPhase = new MainPhase { CanEndPhase = true };
        menu.ActivableCards.Add(perfume);
        menu.ActivableDescs.Add(0);
        menu.ActivableIndexes.Add(0);
        menu.SpellSetableCards.Add(_own.Hand[2]);
        menu.SpellSetableCards.Add(_own.Hand[3]);
        var move = _ai.OnSelectIdleCmd(menu);
        Check(move.Action == MainPhaseAction.MainAction.Activate && move.Index == 0,
            "Recheck the legal Perfume offer after the Chick cost");
        _own.Hand.Remove(perfume);
        _own.SpellZone[0] = perfume;
        perfume.Location = L.SpellZone;
        _ai.OnMove(perfume, 0, (int)L.Hand, 0, (int)L.SpellZone);
        Link(perfume);
        var targets = negated ? new[] { decoy, gold } : new[] { gold };
        Check(Pick(HintMsg.SpSummon, targets) == gold,
            "Target the paid Gold Leo even after a negated Chick, negated=" + negated);
        End();
    }
}
