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

// Compile this file with csc /langversion:6 /reference:WindBot.exe next to
// a built WindBot.exe. Run from that directory with the explicit Standard
// cards.cdb and AI_FlameSwordsman.ydk paths as arguments. No Lua is executed.
internal sealed class FlameSwordsmanChecks
{
    private const int Fighter = 1047075, Salamandra = 37531679, DarkFlare = 94979322, Sword = 35697544;
    private const int Realm = 73714736, Fusion = 9102835, Chain = 62091148, Durendal = 37478723;
    private const int Dragon = 36319131, Ultimate = 324483, Flame = 45231177, Storm = 14532163;
    private const int Veiler = 97268402, Ash = 14558127;
    private const CardLocation Hand = CardLocation.Hand, Monster = CardLocation.MonsterZone;
    private const CardLocation Spell = CardLocation.SpellZone, Grave = CardLocation.Grave;
    private const CardLocation Deck = CardLocation.Deck, Extra = CardLocation.Extra;
    private static readonly List<int> MainCards = new List<int>();
    private static readonly List<int> ExtraCards = new List<int>();
    private static readonly Dictionary<int, int> Printings = new Dictionary<int, int>();
    private static int _passed;
    private readonly Duel _duel = new Duel { Player = 0, Phase = DuelPhase.Main1, Turn = 2 };
    private readonly GameAI _ai;
    private ClientField Bot { get { return _duel.Fields[0]; } }
    private ClientField Enemy { get { return _duel.Fields[1]; } }

    private FlameSwordsmanChecks()
    {
        Bot.Init(MainCards.Count, 0, 0);
        Enemy.Init(40, 0, 1);
        Bot.SetInitialDeck(MainCards.Select(NamedCard.Get));
        foreach (int id in ExtraCards)
            Bot.ExtraDeck.Add(Card(id, Extra));
        Bot.LifePoints = Enemy.LifePoints = 8000;
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false, Dialog = "default", Deck = "FlameSwordsman" }), _duel);
        _ai.Executor = new FlameSwordsmanExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static void Check(bool success, string label)
    {
        if (!success)
            throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
        _passed++;
    }

    private static ClientCard Card(int id, CardLocation location, int controller = 0)
    {
        int printing;
        if (controller == 0 && Printings.TryGetValue(id, out printing))
            id = printing;
        var card = new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = controller };
        if (id == 0)
            return card;
        foreach (string prop in new[] { "Type", "Level", "Race", "Attribute", "Attack", "Defense" })
            typeof(ClientCard).GetProperty(prop).SetValue(card, typeof(NamedCard).GetProperty(prop).GetValue(card.Data));
        return card;
    }

    private ClientCard Put(int id, CardLocation location, int controller = 0)
    {
        var card = Card(id, location, controller);
        var field = _duel.Fields[controller];
        if (location == Hand)
            field.Hand.Add(card);
        if (location == Grave)
            field.Graveyard.Add(card);
        if (location == Spell || location == Monster)
        {
            var zones = location == Spell ? field.SpellZone : field.MonsterZone;
            card.Sequence = Array.IndexOf(zones, null);
            zones[card.Sequence] = card;
        }
        if (controller == 0 && MainCards.Contains(id))
            typeof(ClientField).GetMethod("TrackRemoveFromDeck", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(Bot, new object[] { id });
        if (controller == 0 && ExtraCards.Contains(id))
            Bot.ExtraDeck.Remove(Bot.ExtraDeck.First(c => c.Id == id));
        return card;
    }

    private void Link(ClientCard card, int offset)
    {
        _ai.OnChaining(card, card.Controller);
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
        _duel.LastChainPlayer = card.Controller;
    }

    private void End(bool negated = false)
    {
        _duel.SolvingChainIndex = 1;
        if (negated)
            _duel.NegatedChainIndexList.Add(1);
        _ai.OnChainSolved(1);
        _ai.OnChainEnd();
        _duel.LastChainPlayer = -1;
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.NegatedChainIndexList.Clear();
        _duel.SolvingChainIndex = 0;
    }

    private bool Offer(ClientCard card, int offset)
    {
        return _ai.OnSelectEffectYn(card, card.Id * 16 + offset);
    }

    private ClientCard Select(int hint, params ClientCard[] cards)
    {
        return _ai.OnSelectCard(cards, 1, 1, hint, false).Single();
    }

    private void Starter()
    {
        Check(!_ai.OnSelectHand(), "choose second");
        var fighter = Put(Fighter, Hand);
        var realm = Put(Realm, Hand);
        var main = _duel.MainPhase;
        main.SummonableCards.Add(fighter);
        main.ActivableCards.Add(realm);
        main.ActivableDescs.Add(0);
        main.ActivableIndexes.Add(3);
        var first = _ai.OnSelectIdleCmd(main);
        Check(first.Action == MainPhaseAction.MainAction.Activate && first.Index == 3, "open Realm before Normal Summon");
        Bot.Hand.Clear();
        Bot.SpellZone[0] = realm;
        realm.Location = Spell;
        Bot.MonsterZone[0] = fighter;
        fighter.Location = Monster;
        _duel.LastSummonPlayer = 0;
        _ai.OnSummoning();
        Check(Offer(fighter, 0), "accept Fighter trigger");
        Link(fighter, 0);
        Link(Card(Ash, Grave, 1), 0);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, Card(Sword, Deck), Card(Fusion, Deck)).Id == Fusion,
            "resolve lower link for Fusion when Realm is up");
        End();
        Put(Fusion, Hand);
        var ash = Put(Ash, Hand);
        Check(Offer(realm, 0), "activate Realm");
        Link(realm, 0);
        Check(Select(HintMsg.ToGrave, ash, fighter) == fighter, "send Fighter over hand trap");
        Bot.MonsterZone[0] = null;
        fighter.Location = Grave;
        Bot.Graveyard.Add(fighter);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.SpSummon, Card(Flame, Extra)).Id == Flame, "summon base Fusion");
        End();
        var flame = Put(Flame, Monster);
        Check(Offer(fighter, 1), "graveyard trigger separate from summon search");
        Link(fighter, 1);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.ToGrave, Card(Salamandra, Deck), Card(Dragon, Extra)).Id == Dragon,
            "mill second-attack Dragon with Fusion already in hand");
        End();
        var dragon = Put(Dragon, Grave);
        Check(!Offer(dragon, 0), "hold Dragon until upgrade");
        var fusion = Bot.Hand.Single(c => c.Id == Fusion);
        Check(_ai.OnSelectEffectYn(fusion, -1), "equip base Fusion");
        Link(fusion, 0);
        Check(Select(HintMsg.Equip, Card(Fighter, Monster, 1), flame) == flame, "keep Fusion on own monster");
        _duel.CurrentChainInfo[0] = new ChainInfo(fusion, 0, 0);
        End();
        Bot.Hand.Remove(fusion);
        fusion.Location = Spell;
        Bot.SpellZone[1] = fusion;
        fusion.SetEquipTarget(flame);
        Check(Offer(fusion, 0), "upgrade base Fusion");
        Link(fusion, 0);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.SpSummon, Card(Dragon, Extra), Card(Flame, Extra), Card(Ultimate, Extra)).Id == Ultimate,
            "choose Ultimate over other offered Fusions");
        End();
        Bot.SpellZone[1] = null;
        Bot.MonsterZone[0] = null;
        fusion.ClearEquipRelations();
        var boss = Put(Ultimate, Monster);
        Check(Offer(dragon, 0), "equip Dragon only after upgrade");
        Link(dragon, 0);
        Check(Select(HintMsg.Equip, Card(Flame, Monster), boss) == boss, "give Ultimate the second strike");
        End();
        Check(!_ai.OnSelectEffectYn(fusion, 96), "reject replacement without own equip target");
        var spare = Put(Fusion, Spell);
        spare.SetEquipTarget(boss);
        Check(_ai.OnSelectEffectYn(spare, 96), "sacrifice spare Fusion to protect Ultimate");
        Check(!Offer(spare, 0), "never downgrade Ultimate through a spare Fusion");
        var salamandra = Put(Salamandra, Grave);
        Check(Offer(salamandra, 0), "use Salamandra equip effect in grave");
        Link(salamandra, 0);
        Check(Select(HintMsg.Equip, Card(Fighter, Monster), boss) == boss, "give Ultimate the Salamandra boost");
        End();
    }

    private void SalamandraOpening()
    {
        var fighter = Put(Fighter, Monster);
        var realm = Put(Realm, Spell);
        var salamandra = Put(Salamandra, Hand);
        var main = _duel.MainPhase;
        main.CanEndPhase = true;
        main.ActivableCards.Add(salamandra);
        main.ActivableDescs.Add(Salamandra * 16);
        main.ActivableIndexes.Add(3);
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.ToEndPhase,
            "do not equip Fighter without an offered Realm send");
        main.ActivableCards.Add(realm);
        main.ActivableDescs.Add(Realm * 16);
        main.ActivableIndexes.Add(1);
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 3,
            "equip opening Salamandra before activating Realm's send");
        Link(salamandra, 0);
        Check(Select(HintMsg.Equip, Card(DarkFlare, Monster), fighter) == fighter, "attach Salamandra to Fighter");
        End();
        Bot.Hand.Remove(salamandra);
        salamandra.Location = Spell;
        Bot.SpellZone[1] = salamandra;
        salamandra.SetEquipTarget(fighter);
        Link(realm, 0);
        Check(Select(HintMsg.ToGrave, Card(Fighter, Monster), fighter) == fighter, "send the equipped copy");
        End();
        Bot.SpellZone[1] = null;
        Bot.MonsterZone[0] = null;
        salamandra.ClearEquipRelations();
        fighter.Location = salamandra.Location = Grave;
        Bot.Graveyard.Add(fighter);
        Bot.Graveyard.Add(salamandra);
        Put(Flame, Monster);
        Check(_ai.OnSelectChain(new[] { salamandra, fighter }, new[] { Salamandra * 16 + 1, Fighter * 16 + 1 },
            new[] { false, false }) == 1, "place Fighter below Salamandra's search");
        Link(fighter, 1);
        Link(salamandra, 1);
        _duel.SolvingChainIndex = 2;
        Check(Select(HintMsg.AddToHand, Card(Chain, Deck), Card(Fusion, Deck)).Id == Fusion,
            "lost equip retrieves Fusion on chain link two");
        Put(Fusion, Hand);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.ToGrave, Card(Salamandra, Deck), Card(Dragon, Extra)).Id == Dragon,
            "Fighter sends Fighting Flame Dragon for the second attack");
        End();
    }

    private void InterruptedEquip()
    {
        var fighter = Put(Fighter, Monster);
        var realm = Put(Realm, Spell);
        var salamandra = Put(Salamandra, Hand);
        _duel.MainPhase.ActivableCards.Add(realm);
        Put(Fusion, Hand);
        Check(!Offer(salamandra, 0), "save Salamandra's equip for Ultimate when Fusion is already held");
        Bot.Hand.Clear();
        Bot.MonsterZone[0] = null;
        fighter.Location = salamandra.Location = Grave;
        Bot.Graveyard.Add(fighter);
        Bot.Graveyard.Add(salamandra);
        Put(Flame, Monster);
        Link(fighter, 1);
        Link(salamandra, 1);
        _duel.NegatedChainIndexList.Add(2);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.ToGrave, Card(Salamandra, Deck), Card(Dragon, Extra)).Id == Dragon,
            "after negation avoid a second copy of the spent Salamandra search");
        End();
        var sword = Put(Sword, Hand);
        Check(Offer(sword, 0), "recover missing Fusion with Sword");
        Link(sword, 0);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, Card(DarkFlare, Deck), Card(Fusion, Deck)).Id == Fusion,
            "search the interrupted line's missing Fusion");
        End();
    }

    private void Interrupted()
    {
        var fighter = Put(Fighter, Monster);
        var sword = Put(Sword, Hand);
        Link(fighter, 0);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, Card(Fusion, Deck), Card(Realm, Deck)).Id == Realm, "search missing Realm first");
        End(true);
        Check(!Offer(fighter, 0) && !_ai.HaveSelectedCards(), "negation still consumes once-per-turn use");
        Check(Offer(sword, 0), "recover negated search with Sword");
        Link(sword, 0);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, Card(Fighter, Deck), Card(Realm, Deck)).Id == Realm,
            "replan from board without assumed Realm");
        End();
        Check(!Offer(sword, 2) && !_ai.HaveSelectedCards(), "reject negate mode without opposing link");
        Link(Card(Veiler, Grave, 1), 0);
        Check(_ai.OnSelectChain(new[] { sword, sword }, new[] { Sword * 16, Sword * 16 + 2 }, new[] { false, false }) == 1,
            "choose offered Sword negate over its search");
        Check(_ai.Executor.OnSelectCard(new[] { Card(Fighter, Deck) }, 1, 1, HintMsg.AddToHand, false) == null,
            "ignore opposing source");
        End();
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(Offer(fighter, 0), "new turn restores Fighter search");
        var fusion = Put(Fusion, Hand);
        Check(!Offer(fusion, 0) && !_ai.HaveSelectedCards(), "never equip spent starter as if it were the Fusion");
    }

    private void Alternate()
    {
        var dark = Put(DarkFlare, Hand);
        Check(Offer(dark, 0), "Dark Flare hand route");
        Link(dark, 0);
        Check(Select(HintMsg.ToGrave, Card(Flame, Extra), Card(Dragon, Extra)).Id == Dragon,
            "Dark Flare sends Dragon from Extra as cost");
        End();
        Put(Dragon, Grave);
        Bot.Hand.Remove(dark);
        dark.Location = Monster;
        Bot.MonsterZone[0] = dark;
        Check(Offer(dark, 2), "tribute Dark Flare for starter");
        Link(dark, 2);
        dark.Location = Grave;
        Bot.MonsterZone[0] = null;
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.SpSummon, Card(Salamandra, Deck), Card(Fighter, Deck)).Id == Fighter,
            "tribute source now in grave still resolves to Fighter");
        End();
        var fighter = Put(Fighter, Grave);
        Link(fighter, 1);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.ToGrave, Card(Dragon, Extra), Card(Salamandra, Deck)).Id == Salamandra,
            "mill Salamandra when missing Fusion");
        End();
        var salamandra = Put(Salamandra, Grave);
        Check(Offer(salamandra, 1), "accept Salamandra search");
        Link(salamandra, 1);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, Card(Chain, Deck), Card(Fusion, Deck)).Id == Fusion,
            "search Fusion before recovery trap");
        End();
        var chain = Put(Chain, Grave);
        Check(!Offer(chain, 1), "no recovery without named materials");
        var flame = Put(Flame, Grave);
        Check(Offer(chain, 1), "recover with both named materials in grave");
        Link(chain, 1);
        _duel.SolvingChainIndex = 1;
        var dragon = Bot.Graveyard.Single(c => c.Id == Dragon);
        var selected = _ai.OnSelectCard(new[] { Card(Flame, Monster), dragon, flame }, 2, 2, HintMsg.FusionMaterial, false);
        Check(selected.Count == 2 && selected.Contains(dragon) && selected.Contains(flame), "shuffle back distinct grave materials");
        End();
    }

    private void Combat()
    {
        var boss = Put(Ultimate, Monster);
        var donor = Put(Fighter, Monster);
        var realm = Put(Realm, Spell);
        _duel.Phase = DuelPhase.BattleStep;
        Bot.BattlingMonster = boss;
        Check(Offer(realm, 1), "transfer ATK to attacking Ultimate");
        Link(realm, 1);
        Check(Select(HintMsg.Faceup, boss, donor) == donor, "never subtract from attacking boss");
        End();
        _duel.Phase = DuelPhase.Damage;
        Check(!Offer(boss, 1), "preserve Ultimate on nonlethal direct attack");
        Put(Dragon, Spell).SetEquipTarget(boss);
        Check(Offer(boss, 1), "double for a lethal pair of direct attacks");
        var wall = Put(89631139, Monster, 1);
        Check(_ai.Executor.OnSelectAttackTarget(boss, new[] { wall }) != null, "battle estimate accounts for doubling");
        Link(boss, 1);
        End(true);
        Check(_ai.Executor.OnSelectAttackTarget(boss, new[] { wall }) == null, "no double assumed after negation");
        var trap = Put(Chain, Spell);
        Link(trap, 0);
        _duel.SolvingChainIndex = 1;
        Check(!_ai.OnSelectYesNo(Chain * 16 + 2), "decline flipping only own effect monster");
        var target = Put(Fighter, Monster, 1);
        Check(_ai.OnSelectYesNo(Chain * 16 + 2) && Select(HintMsg.Faceup, boss, target) == target,
            "flip opposing effect monster");
        End();
        var hidden = Put(0, Monster, 1);
        hidden.Position = (int)CardPosition.FaceDownDefence;
        Link(boss, 0);
        Check(Select(HintMsg.Destroy, hidden, target, wall) == wall, "destroy stronger visible threat over unknown card");
        End();
        _duel.Phase = DuelPhase.BattleStep;
        var sword = Put(Sword, Hand);
        Check(Offer(sword, 1), "select attack-declaration mode of Sword");
        Link(sword, 1);
        Check(Select(HintMsg.Destroy, boss, wall) == wall, "destroy only an opposing card with Sword");
        End();
    }

    private void Support()
    {
        var durendal = Put(Durendal, Hand);
        var enemy = Put(89631139, Monster, 1);
        var storm = Put(Storm, Hand);
        var main = _duel.MainPhase;
        main.ActivableCards.Add(storm);
        main.ActivableCards.Add(durendal);
        main.ActivableDescs.Add(0);
        main.ActivableDescs.Add(0);
        main.ActivableIndexes.Add(0);
        main.ActivableIndexes.Add(2);
        var start = _ai.OnSelectIdleCmd(main);
        Check(start.Action == MainPhaseAction.MainAction.Activate && start.Index == 2,
            "preserve sole Durendal target before Lightning Storm");
        Check(Offer(durendal, 0), "start with Durendal on enemy board");
        Link(durendal, 0);
        _duel.CurrentChainInfo[0] = new ChainInfo(durendal, 0, 0);
        Check(Select(HintMsg.Equip, enemy) == enemy, "Durendal permits opposing equip target");
        End();
        Bot.Hand.Remove(durendal);
        durendal.Location = Spell;
        Bot.SpellZone[0] = durendal;
        durendal.SetEquipTarget(enemy);
        Check(Offer(durendal, 0), "accept Durendal search only while equipped");
        Link(durendal, 0);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, Card(Fighter, Deck)).Id == Fighter, "Durendal retrieves Fighter");
        End();
        durendal.SetEquipTarget(null);
        Bot.SpellZone[0] = null;
        Put(Fighter, Hand);
        Check(Offer(storm, 0), "Storm clears attack position after securing starter");
        Put(10045474, Spell, 1);
        Link(storm, 0);
        Check(_ai.OnSelectOption(new[] { Storm * 16, Storm * 16 + 1 }) == 1, "Storm prioritizes back row");
        Check(_ai.OnSelectOption(new[] { Storm * 16 }) == 0, "respect sole Storm option");
        End();
    }

    private void SwordStarter()
    {
        var sword = Put(Sword, Hand);
        Check(Offer(sword, 0), "open with Fighting Flame Sword");
        Link(sword, 0);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, Card(Fighter, Deck), Card(DarkFlare, Deck)).Id == DarkFlare,
            "standalone Sword brings the Dragon and starter through Dark Flare");
        End(true);
        Link(Card(23434538, Grave, 1), 0);
        End();
        Link(sword, 0);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, Card(DarkFlare, Deck), Card(Fighter, Deck)).Id == Fighter,
            "prefer shorter normal summon under resolved Maxx C");
        End();
    }

    private void SharedResponses()
    {
        var reinforcement = Put(32807846, Hand);
        Check(_ai.OnSelectEffectYn(reinforcement, -1), "Reinforcement opens a starter line");
        Link(reinforcement, 0);
        _duel.SolvingChainIndex = 1;
        Check(Select(HintMsg.AddToHand, Card(Fighter, Deck)).Id == Fighter, "Reinforcement retrieves Fighter");
        End();
        Put(Fighter, Hand);
        Check(!_ai.OnSelectEffectYn(reinforcement, -1), "save redundant Reinforcement");
        var duster = Put(18144506, Hand);
        Check(!_ai.OnSelectEffectYn(duster, -1), "save Duster against an empty board");
        Put(0, Spell, 1).Position = (int)CardPosition.FaceDownDefence;
        Check(_ai.OnSelectEffectYn(duster, -1), "clear a lone set card before committing");
        _duel.Player = 1;
        Check(Offer(Put(23434538, Hand), 0), "Maxx C on opponent turn");
        var enemy = Put(Fighter, Monster, 1);
        Link(enemy, 0);
        Check(_ai.OnSelectEffectYn(Put(Ash, Hand), -1), "Ash against a search");
        foreach (int id in new[] { Veiler, 10045474 })
        {
            Check(_ai.OnSelectEffectYn(Put(id, Hand), -1) &&
                Select(HintMsg.Disable, Card(89631139, Monster, 1), enemy) == enemy,
                "target the activating monster with " + NamedCard.Get(id).Name);
        }
        End();
        _duel.Player = 0;
        var opposingAsh = Put(Ash, Grave, 1);
        Link(opposingAsh, 0);
        Check(_ai.OnSelectEffectYn(Put(24224830, Hand), -1)
            && Select(HintMsg.Remove, Card(Veiler, Grave, 1), opposingAsh) == opposingAsh, "Called by answers the grave threat");
        End();
    }

    private static void Main(string[] args)
    {
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        typeof(Executor).Assembly.GetType("WindBot.Program")
            .GetProperty("Rand", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .SetValue(null, new Random(21));
        bool extra = false;
        foreach (string line in File.ReadAllLines(args[1]))
        {
            if (line == "#extra") extra = true;
            if (line == "!side") break;
            int id;
            if (!int.TryParse(line, out id))
                continue;
            var printed = new ClientCard(id, extra ? Extra : Deck, 0);
            if (printed.Data == null)
                throw new InvalidDataException("Missing printing " + id);
            Printings[printed.Id] = id;
            (extra ? ExtraCards : MainCards).Add(printed.Id);
        }
        Check(MainCards.Count == 40 && ExtraCards.Count == 8
            && MainCards.Concat(ExtraCards).All(id => NamedCard.Get(id) != null), "Standard deck IDs and counts");
        new FlameSwordsmanChecks().Starter();
        new FlameSwordsmanChecks().SalamandraOpening();
        new FlameSwordsmanChecks().InterruptedEquip();
        new FlameSwordsmanChecks().Interrupted();
        new FlameSwordsmanChecks().Alternate();
        new FlameSwordsmanChecks().Combat();
        new FlameSwordsmanChecks().Support();
        new FlameSwordsmanChecks().SwordStarter();
        new FlameSwordsmanChecks().SharedResponses();
        Console.WriteLine(_passed + " synthetic checks passed.");
    }
}
