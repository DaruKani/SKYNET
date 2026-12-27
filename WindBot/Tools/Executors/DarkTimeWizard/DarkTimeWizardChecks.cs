// Compile with csc /langversion:6 /reference:WindBot.exe DarkDarkTimeWizardChecks.cs in an isolated
// WindBot output directory. Run DarkDarkTimeWizardChecks.exe <standard/cards.cdb> <AI_DarkTimeWizard.ydk>.
// Synthetic client offers only. No Lua execution, generated coin results or live games.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

internal sealed class DarkTimeWizardChecks
{
    private const int Wizard = 71625222, Tomorrow = 26273196, Deployment = 6498706, Instant = 1845204;
    private const int Dark = 40235813, Exceed = 17242022, Rocket = 4040906, Panther = 77482666;
    private const int Knight = 4881365, Fisherman = 76660178, Jinzo = 40275470;
    private const int Box = 2606417, Robber = 65118318, BlueEyes = 89631139;
    private const int Search = Dark * 16 + 1, Toss = Dark * 16 + 2;
    private static readonly List<int> MainDeck = new List<int>();
    private static readonly List<int> Extra = new List<int>();
    private static int _passed;
    private readonly Duel _duel = new Duel { Turn = 2, Phase = DuelPhase.Main1, IsNewRule = true, IsNewRule2020 = true };
    private readonly GameAI _ai;
    private ClientField Bot { get { return _duel.Fields[0]; } }
    private ClientField Enemy { get { return _duel.Fields[1]; } }

    private DarkTimeWizardChecks()
    {
        Bot.Init(MainDeck.Count, 0, 0);
        Bot.SetInitialDeck(MainDeck.Select(NamedCard.Get));
        Enemy.Init(40, 0, 1);
        Bot.LifePoints = Enemy.LifePoints = 8000;
        foreach (int id in Extra)
            Bot.ExtraDeck.Add(Card(id, CardLocation.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "DarkTimeWizard", Dialog = "default" }), _duel);
        _ai.Executor = new DarkTimeWizardExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static void Check(bool success, string label)
    {
        if (!success) throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
        _passed++;
    }

    private static void Set(ClientCard card, string property, int value)
    {
        typeof(ClientCard).GetProperty(property).SetValue(card, value);
    }

    private static ClientCard Card(int id, CardLocation location = CardLocation.Deck, int player = 0)
    {
        if (id == 0)
            return new ClientCard(0, location, 0, (int)CardPosition.FaceDownDefence) { Controller = player };
        var card = new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        foreach (string field in new[] { "Type", "Level", "Attribute", "Attack", "Defense" })
            Set(card, field, (int)typeof(NamedCard).GetProperty(field).GetValue(card.Data));
        return card;
    }

    private ClientCard Place(int id, CardLocation location, int slot = 0, int player = 0)
    {
        var field = _duel.Fields[player];
        int printing = player == 0 ? MainDeck.Concat(Extra).First(raw => new ClientCard(raw, CardLocation.Deck, 0).Id == id) : id;
        ClientCard card = Card(printing, location, player);
        card.Sequence = slot;
        if (location == CardLocation.Hand) field.Hand.Add(card);
        if (location == CardLocation.MonsterZone) field.MonsterZone[slot] = card;
        if (location == CardLocation.SpellZone) field.SpellZone[slot] = card;
        if (location == CardLocation.Grave) field.Graveyard.Add(card);
        if (player == 0)
        {
            ClientCard extra = Bot.ExtraDeck.FirstOrDefault(c => c.Id == card.Id);
            if (extra != null)
                Bot.ExtraDeck.Remove(extra);
            else
            {
                typeof(ClientField).GetMethod("TrackRemoveFromDeck", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(Bot, new object[] { card.RawId });
                Bot.Deck.RemoveAt(Bot.Deck.Count - 1);
            }
        }
        return card;
    }

    private void Chain(ClientCard card, int desc = 0)
    {
        _ai.OnChaining(card, card.Controller);
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, desc));
        _duel.LastChainPlayer = card.Controller;
    }

    private void End(bool negated = false)
    {
        for (int i = _duel.CurrentChain.Count; i > 0; i--)
        {
            _duel.SolvingChainIndex = i;
            if (negated && i == _duel.CurrentChain.Count) _duel.NegatedChainIndexList.Add(i);
            _ai.OnChainSolved(i);
        }
        _ai.OnChainEnd();
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.NegatedChainIndexList.Clear();
        _duel.LastChainPlayer = -1;
        _duel.SolvingChainIndex = 0;
    }

    private ClientCard Pick(int hint, params ClientCard[] cards)
    {
        return _ai.OnSelectCard(cards, 1, 1, hint, false).Single();
    }

    private void OriginalWizard()
    {
        Check(!_ai.Executor.OnSelectHand(), "prefer going second");
        var wizard = Place(Wizard, CardLocation.MonsterZone);
        Check(!_ai.OnSelectEffectYn(wizard, Wizard * 16), "reject a coin toss against an empty board");
        Place(0, CardLocation.MonsterZone, 0, 1);
        Bot.LifePoints = 250;
        Check(!_ai.OnSelectEffectYn(wizard, Wizard * 16) && !_ai.HaveSelectedCards(), "reject exactly lethal 250 LP risk");
        Bot.LifePoints++;
        Check(_ai.OnSelectEffectYn(wizard, Wizard * 16), "accept a safe attempt against an unidentified defender");
        Set(wizard, "Attack", 1501);
        Bot.LifePoints = 750;
        Check(!_ai.OnSelectEffectYn(wizard, Wizard * 16), "use current ATK for original Wizard damage");
        Bot.LifePoints++;
        var rocket = Place(Rocket, CardLocation.MonsterZone, 1);
        Check(_ai.OnSelectEffectYn(wizard, Wizard * 16), "exclude protected Rocket and floor odd damage");
        Set(rocket, "Disabled", 1);
        Check(!_ai.OnSelectEffectYn(wizard, Wizard * 16), "disabled Rocket loses destruction protection");
        Set(wizard, "Disabled", 1);
        Bot.LifePoints = 8000;
        Place(BlueEyes, CardLocation.MonsterZone, 1, 1);
        Check(!_ai.OnSelectEffectYn(wizard, Wizard * 16), "negated Wizard declines activation");
    }

    private void DeploymentLine()
    {
        var deployment = Place(Deployment, CardLocation.Hand);
        var wizard = Place(Wizard, CardLocation.Hand);
        var instant = Place(Instant, CardLocation.Hand);
        Place(BlueEyes, CardLocation.MonsterZone, 0, 1);
        Bot.LifePoints = 250;
        Check(!_ai.OnSelectEffectYn(deployment, 0), "Deployment accounts for the new Wizard's ATK");
        Bot.LifePoints = 8000;
        var main = _duel.MainPhase;
        main.ActivableCards.Add(instant);
        main.ActivableCards.Add(deployment);
        main.ActivableDescs.Add(0);
        main.ActivableDescs.Add(0);
        main.ActivableIndexes.Add(0);
        main.ActivableIndexes.Add(1);
        main.SummonableCards.Add(wizard);
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1, "Deployment before Instant or a normal summon");
        Chain(deployment);
        Chain(Card(23434538, CardLocation.Grave, 1));
        _duel.SolvingChainIndex = 1;
        ClientCard reveal = Bot.ExtraDeck.First(c => c.Id == Tomorrow);
        Check(Pick(HintMsg.Confirm, reveal) == reveal, "reveal offered Tomorrow under newer link");
        ClientCard fromDeck = Card(Wizard);
        Check(Pick(HintMsg.SpSummon, wizard, fromDeck) == fromDeck, "prefer the deck Wizard to the hand copy");
        End();
        Place(Wizard, CardLocation.MonsterZone);
        Check(!_ai.OnSelectEffectYn(deployment, 0), "avoid duplicate Wizard exposure");
        Bot.MonsterZone[0] = null;
        Bot.ExtraDeck.Clear();
        Check(!_ai.OnSelectEffectYn(deployment, 0) && !_ai.HaveSelectedCards(), "reject Deployment after reveal loss");
    }

    private void TomorrowRisk()
    {
        var instant = Place(Instant, CardLocation.Hand);
        var enemy = Place(BlueEyes, CardLocation.MonsterZone, 0, 1);
        Set(enemy, "Attack", 0);
        Bot.LifePoints = 3500;
        Check(!_ai.OnSelectEffectYn(instant, 0), "1000 LP plus 2500 printed damage is lethal");
        Bot.LifePoints++;
        Check(_ai.OnSelectEffectYn(instant, 0), "Instant Fusion with one LP margin");
        Chain(instant);
        _duel.SolvingChainIndex = 1;
        var choice = Bot.ExtraDeck.First(c => c.Id == Tomorrow);
        Check(Pick(HintMsg.SpSummon, choice) == choice, "only summon offered Tomorrow");
        End();
        var tomorrow = Place(Tomorrow, CardLocation.MonsterZone);
        Bot.LifePoints = 2500;
        Check(!_ai.OnSelectEffectYn(tomorrow, Tomorrow * 16), "reassess both sides after LP loss");
        Bot.LifePoints++;
        Check(_ai.OnSelectEffectYn(tomorrow, Tomorrow * 16), "do not charge Instant Fusion twice");
        Chain(tomorrow);
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectOption(new[] { 61, 60 }) == 0, "use an offered coin index");
    }

    private void DarkModes()
    {
        var dark = Place(Dark, CardLocation.Hand);
        Place(Rocket, CardLocation.Hand);
        Check(_ai.OnSelectEffectYn(dark, Dark * 16), "open with Dark search on empty board");
        Chain(dark, Dark * 16);
        Check(_ai.OnSelectOption(new[] { Search }) == 0, "single search option");
        Check(!_ai.OnSelectEffectYn(Card(Dark, CardLocation.Hand), Dark * 16), "avoid self-chain");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Panther), Card(Knight)).Id == Knight, "search Knight with a revealed partner");
        End();
        Check(!_ai.OnSelectEffectYn(dark, Dark * 16), "no repeated search");
        Place(BlueEyes, CardLocation.MonsterZone, 0, 1);
        Check(_ai.OnSelectEffectYn(dark, Dark * 16), "flip remains available after search");
        Chain(dark, Dark * 16);
        Check(_ai.OnSelectOption(new[] { Toss }) == 0, "single toss option");
        End(true);
        Check(!_ai.OnSelectEffectYn(dark, Dark * 16), "interrupted flip remains spent");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(_ai.OnSelectEffectYn(dark, Dark * 16), "new turn restores modes");
        Chain(dark, Dark * 16);
        Check(_ai.OnSelectOption(new[] { Search, Toss }) == 1, "prefer toss into a live board");
        End();
        Check(_ai.OnSelectEffectYn(dark, Dark * 16), "search separately reset");
    }

    private void RespondWithDark()
    {
        _duel.Player = 1;
        var dark = Place(Dark, CardLocation.SpellZone);
        dark.Position = (int)CardPosition.FaceDownDefence;
        var monster = Place(Knight, CardLocation.MonsterZone, 0, 1);
        Check(!_ai.OnSelectEffectYn(dark, Dark * 16), "hold against one idle monster");
        Chain(monster, Knight * 16 + 1);
        Check(_ai.OnSelectChain(new[] { dark }, new[] { Dark * 16 }, new[] { false }) == 0,
            "respond to one opponent monster effect");
        Chain(dark, Dark * 16);
        Check(_ai.OnSelectOption(new[] { Search, Toss }) == 1, "Dark at chain link two remembers the opposing link");
        _duel.SolvingChainIndex = 2;
        Check(_ai.OnSelectOption(new[] { 60, 61 }) == 0, "coin choice is separate from the mode");
        End();
        Chain(monster, Knight * 16 + 1);
        Check(!_ai.OnSelectEffectYn(dark, Dark * 16), "spent flip does not cause a second response");
    }

    private void FollowUp()
    {
        var knight = Place(Knight, CardLocation.MonsterZone);
        Chain(knight, Knight * 16 + 1);
        _duel.SolvingChainIndex = 1;
        var dark = Card(Dark);
        var robber = Card(Robber);
        var picks = _ai.OnSelectCard(new[] { Card(Box), robber, dark, Card(Dark) }, 1, 2, HintMsg.AddToHand, false);
        Check(picks.SequenceEqual(new[] { dark, robber }), "Knight adds two distinct names");
        Check(_ai.OnSelectCard(new[] { Card(Box), robber }, 0, 1, HintMsg.AddToHand, true).Single() == robber,
            "finishable subgroup picks the second name");
        Check(Pick(HintMsg.Discard, Card(Dark, CardLocation.Hand), Card(Robber, CardLocation.Hand)).Id == Robber,
            "discard reusable Graverobber");
        End();
        Chain(Card(Panther, CardLocation.MonsterZone));
        Check(_ai.OnSelectOption(new[] { Panther * 16 + 3, Panther * 16 + 2 }) == 1, "Panther chooses the recruitment option");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Knight), Card(Jinzo)).Id == Jinzo, "avoid a spent Knight search");
        End();
        _duel.Turn++;
        _ai.OnNewTurn();
        Chain(Card(Panther, CardLocation.MonsterZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Jinzo), Card(Knight)).Id == Knight, "Knight priority resets");
        End();
        var enemy = Place(BlueEyes, CardLocation.MonsterZone, 0, 1);
        var weaker = Place(Rocket, CardLocation.MonsterZone, 1, 1);
        Chain(Card(Rocket, CardLocation.Hand));
        Check(Pick(HintMsg.ToGrave, Card(Box), Card(Robber)).Id == Robber, "Rocket sends reusable trap as cost");
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectYesNo(Rocket * 16 + 3) && Pick(HintMsg.Faceup, weaker, enemy) == enemy,
            "Rocket weakens highest offered ATK");
        Set(enemy, "Attack", 0);
        Set(weaker, "Attack", 0);
        Check(!_ai.OnSelectYesNo(Rocket * 16 + 3), "decline pointless reduction");
        End();
        _duel.Player = 1;
        Chain(Card(Box, CardLocation.SpellZone), Box * 16 + 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, Card(Jinzo), Card(Fisherman)).Id == Fisherman, "Box summons Fisherman into an enemy board");
        End();
        Chain(Card(Robber, CardLocation.SpellZone));
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectYesNo(Robber * 16 + 2), "accept optional Graverobber revival");
        ClientCard publicGrave = Card(BlueEyes, CardLocation.Grave, 1);
        Check(Pick(HintMsg.SpSummon, Card(Wizard, CardLocation.Grave), publicGrave) == publicGrave,
            "Graverobber can use a stronger public opposing GY offer");
    }

    private void GraverobberAndKnight()
    {
        var robber = Place(Robber, CardLocation.Grave);
        var unusable = Place(6498706, CardLocation.Grave, 0, 1);
        Check(!_ai.OnSelectEffectYn(robber, Robber * 16 + 1), "keep Graverobber without a useful set target");
        var duster = Place(18144506, CardLocation.Grave, 0, 1);
        Check(_ai.OnSelectEffectYn(robber, Robber * 16 + 1), "recover a public opposing staple");
        Chain(robber, Robber * 16 + 1);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.Set, unusable, duster) == duster, "prefer the supported public spell");
        Check(Pick(HintMsg.Set, duster, Card(Dark, CardLocation.Grave)).Id == Dark,
            "recover our Dark Time Wizard first");
        End();
        var knight = Place(Knight, CardLocation.MonsterZone);
        var defender = Place(Wizard, CardLocation.MonsterZone, 0, 1);
        knight.CanDirectAttack = true;
        Enemy.LifePoints = 1650;
        Check(_ai.Executor.OnSelectAttackTarget(knight, new[] { defender }) != null &&
            _ai.OnSelectBattleDirectAttack(), "Knight chooses lethal direct damage when offered");
    }

    private void PreserveDark()
    {
        var knight = Place(Knight, CardLocation.Hand);
        var dark = Place(Dark, CardLocation.Hand);
        _duel.Phase = DuelPhase.Draw;
        Place(BlueEyes, CardLocation.MonsterZone, 0, 1);
        Check(_ai.OnSelectChain(new[] { dark }, new[] { Dark * 16 }, new[] { false }, 0) == -1,
            "wait through Draw so Knight can reveal Dark before a coin toss");
        _duel.Phase = DuelPhase.Main1;
        var main = _duel.MainPhase;
        main.ActivableCards.Add(dark);
        main.ActivableCards.Add(knight);
        main.ActivableDescs.Add(Dark * 16);
        main.ActivableDescs.Add(Knight * 16);
        main.ActivableIndexes.Add(0);
        main.ActivableIndexes.Add(1);
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1,
            "Knight reveals Dark before losing its only reveal");
        Chain(knight);
        Check(Pick(HintMsg.Confirm, dark) == dark, "use the offered Dark for Knight");
        Check(!_ai.OnSelectEffectYn(dark, Dark * 16), "do not chain a coin toss to the reveal");
        End();
        Bot.Hand.Remove(knight);
        knight.Location = CardLocation.MonsterZone;
        Bot.MonsterZone[0] = knight;
        Chain(knight, Knight * 16 + 1);
        Check(!_ai.OnSelectEffectYn(dark, Dark * 16), "finish Knight's search before choosing between Dark's modes");
        End();
        var robber = Place(Robber, CardLocation.Grave);
        Chain(dark);
        Check(_ai.OnSelectOption(new[] { Toss, Search }) == 1,
            "preserve Knight and resolve the Rocket search with Graverobber available");
        End();
        _duel.Turn++;
        _ai.OnNewTurn();
        Enemy.MonsterZone[0] = null;
        Chain(dark);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Panther), Card(Rocket)).Id == Rocket,
            "single-mode search without a SELECT_OPTION packet finds Rocket");
        End();
        Bot.Hand.Remove(dark);
        dark.Location = CardLocation.Grave;
        Bot.Graveyard.Add(dark);
        Check(!_ai.OnSelectEffectYn(robber, Robber * 16 + 1), "save the only returning Dark for the End Phase");
        Chain(Card(Rocket, CardLocation.Hand));
        Check(Pick(HintMsg.ToGrave, Card(Dark), Card(Robber), Card(Box)).Id == Box,
            "Rocket sends Box while Graverobber is live");
        var box = Place(Box, CardLocation.Grave);
        Check(_ai.OnSelectEffectYn(robber, Robber * 16 + 1), "Graverobber can now set Box");
        Chain(robber);
        _duel.SolvingChainIndex = 2;
        Check(Pick(HintMsg.Set, dark, box) == box, "set Box instead of the returning Dark");
        End();
        Place(Box, CardLocation.Hand);
        Chain(Card(Rocket, CardLocation.Hand));
        Check(Pick(HintMsg.ToGrave, Card(Dark), Card(Robber), Card(Box)).Id == Dark,
            "send spare Dark instead of duplicating a Box in hand");
        End();
        _duel.Turn++;
        _ai.OnNewTurn();
        Chain(robber);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.Set, box, dark) == dark, "Dark reservation expires on turn change");
        End();
        Place(Rocket, CardLocation.MonsterZone, 1);
        Chain(Card(Dark, CardLocation.SpellZone));
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Rocket), Card(Panther)).Id == Panther,
            "extend with Panther instead of searching a second Rocket");
    }

    private void TwoTraps()
    {
        Place(BlueEyes, CardLocation.MonsterZone, 0, 1);
        var partner = Place(Panther, CardLocation.Hand);
        Chain(Card(Dark, CardLocation.SpellZone));
        Check(_ai.OnSelectOption(new[] { Toss, Search }) == 1, "Dark finds Knight before risking the Panther opening");
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.AddToHand, Card(Knight), Card(Rocket)).Id == Knight, "Panther can reveal for Knight");
        End();
        Chain(Place(Knight, CardLocation.MonsterZone), Knight * 16 + 1);
        _duel.SolvingChainIndex = 1;
        var pair = _ai.OnSelectCard(new[] { Card(Dark), Card(Box), Card(Robber) }, 1, 2, HintMsg.AddToHand, false);
        Check(pair.Count == 2 && pair.All(c => c.IsCode(Box, Robber)), "take both traps when Dark returns later");
        var robber = Place(Robber, CardLocation.Hand);
        var box = Place(Box, CardLocation.Hand);
        Check(Pick(HintMsg.Discard, robber, box, partner) == partner, "discard the spent reveal and keep both traps");
        End();
        _duel.Phase = DuelPhase.End;
        Check(!_ai.OnSelectEffectYn(Place(Dark, CardLocation.Hand), Dark * 16),
            "do not immediately gamble the returning Dark with Knight on the field");
    }

    private void ExceedLine()
    {
        var main = _duel.MainPhase;
        main.CanEndPhase = true;
        main.SpecialSummonableCards.Add(Bot.ExtraDeck.First(c => c.Id == Exceed));
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.ToEndPhase && !_ai.HaveSelectedCards(),
            "reject Exceed without a public tribute");
        var weak = Place(Knight, CardLocation.MonsterZone, 0, 1);
        var strong = Place(BlueEyes, CardLocation.MonsterZone, 1, 1);
        var third = Place(Jinzo, CardLocation.MonsterZone, 2, 1);
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon, "take an offered Exceed summon");
        Check(Pick(HintMsg.Release, weak, third, strong) == strong, "release the highest opposing threat");
        Enemy.MonsterZone[1] = null;
        _ai.CleanSelectMaterials(); // GameBehavior.OnSpSummoning ends SelectUnselect material collection.
        _ai.OnSpSummoning();
        _ai.OnSpSummoned();
        var exceed = Place(Exceed, CardLocation.MonsterZone);
        var wizard = Place(Wizard, CardLocation.Grave);
        var knight = Place(Knight, CardLocation.Grave);
        Check(_ai.OnSelectEffectYn(exceed, Exceed * 16), "accept Exceed trigger");
        Chain(exceed, Exceed * 16);
        _duel.SolvingChainIndex = 1;
        Check(Pick(HintMsg.SpSummon, knight, wizard) == wizard, "revive Wizard on favorable board");
        Bot.LifePoints = 1950;
        Check(Pick(HintMsg.SpSummon, wizard, knight) == knight, "switch to Knight when a miss would be lethal");
    }

    public static void Main(string[] args)
    {
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        var group = MainDeck;
        foreach (string line in File.ReadAllLines(args[1]))
        {
            if (line == "#extra") group = Extra;
            if (line == "!side") break;
            int id;
            if (int.TryParse(line, out id)) group.Add(id);
        }
        Check(MainDeck.Count == 40 && MainDeck.Concat(Extra).All(id => NamedCard.Get(id) != null),
            "all deck printings resolve in Standard database");
        new DarkTimeWizardChecks().OriginalWizard();
        new DarkTimeWizardChecks().DeploymentLine();
        new DarkTimeWizardChecks().TomorrowRisk();
        new DarkTimeWizardChecks().DarkModes();
        new DarkTimeWizardChecks().RespondWithDark();
        new DarkTimeWizardChecks().FollowUp();
        new DarkTimeWizardChecks().GraverobberAndKnight();
        new DarkTimeWizardChecks().PreserveDark();
        new DarkTimeWizardChecks().TwoTraps();
        new DarkTimeWizardChecks().ExceedLine();
        Console.WriteLine("Passed " + _passed + " synthetic checks.");
    }
}
