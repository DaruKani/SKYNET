using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

// Synthetic legal-offer and callback checks. These exercise the compiled
// executor but do not execute Lua or establish that a complete combo resolves.
internal static class Shaddoll_2025Checks
{
    private const int Wendi = 51023024, Grysta = 95072744, Beast = 3717252;
    private const int Dragon = 77723643, Squamata = 30328508, Hedgehog = 4939890;
    private const int Ariel = 97518132, Veiler = 97268402, MaxxC = 23434538;
    private const int Void = 61345801, ElFusion = 6417578, Lev = 34950192;
    private const int Fusion = 44394295, Schism = 21011044, Droll = 94145021;
    private const int Resh = 23912837, Evil = 97051536, Purulia = 84192580;
    private const int Mesh = 32467459, Construct = 20366274, Apkallone = 50907446;
    private const int Shekhinaga = 74822425, Anoyatyllis = 19261966, Perfume = 81196066;
    private const int Wendikuruhu = 8852158, Winda = 94977269;
    private const int Armageddon = 28985331, Ash = 14558127, LinkConstruct = 86938484;
    private const int Faimena = 1498449, Scheiren = 572850, Cartesia = 95515789;
    private const int Granguignol = 24915933;
    private const int BlueEyes = 89631139, BlueEyesAlternative = 38517737;
    private const int BlueEyesSpiritDragon = 59822133;
    private const int DimensionShifter = 91800273, Beelze = 34408491;
    private const int CyberDragon = 70095154, Rampage = 84058253, Fuwalos = 42141493;
    private const int TradeIn = 38120068;
    private const int DarkMagician = 46986414;
    private const int HopeHarbinger = 63767246, ReturnDragonLords = 6853254;
    private const int DarkMagicalCircle = 47222536, EternalSoul = 48680970;
    private const int MagicianNavigation = 7922915, CyberDragonInfinity = 10443957;
    private const int TirasKeeperOfGenesis = 31386180;
    private const int OrcustCymbalSkeleton = 21441617;
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static readonly List<Dictionary<string, object>> Results = new List<Dictionary<string, object>>();
    private static readonly List<int> MainDeck = new List<int>();
    private static readonly List<int> ExtraDeck = new List<int>();
    private static readonly List<int> SideDeck = new List<int>();
    private static readonly Dictionary<string, object> LevComboEvidence = new Dictionary<string, object>();

    private sealed class Fixture
    {
        internal readonly Duel Duel = new Duel();
        internal readonly GameAI AI;
        internal readonly Shaddoll_2025Executor Executor;
        internal ClientField Bot { get { return Duel.Fields[0]; } }
        internal ClientField Enemy { get { return Duel.Fields[1]; } }

        internal Fixture()
        {
            Bot.Init(MainDeck.Count, 0, 0);
            Enemy.Init(40, 0, 1);
            Bot.LifePoints = 8000;
            Enemy.LifePoints = 8000;
            Bot.SetInitialDeck(MainDeck.Select(NamedCard.Get));
            foreach (int id in ExtraDeck)
                Bot.ExtraDeck.Add(Card(id, CardLocation.Extra));
            Duel.Turn = 1;
            Duel.Player = 0;
            Duel.Phase = DuelPhase.Main1;
            Duel.IsNewRule = true;
            Duel.IsNewRule2020 = true;
            AI = new GameAI(new GameClient(new WindBotInfo
            {
                Chat = false,
                Deck = "Shaddoll_2025",
                Dialog = "default"
            }), Duel);
            Executor = new Shaddoll_2025Executor(AI, Duel);
            AI.Executor = Executor;
            Executor.Deck = "AI_Shaddoll_2025";
            AI.OnNewTurn();
            AI.OnNewPhase();
        }

        internal ClientCard Add(int id, CardLocation location, int controller = 0, bool faceDown = false,
            bool unqueried = false)
        {
            ClientCard card = unqueried ? new ClientCard(id, location, 0, 0) : Card(id, location, faceDown);
            card.Controller = controller;
            ClientField field = Duel.Fields[controller];
            if (location == CardLocation.Hand) field.Hand.Add(card);
            else if (location == CardLocation.Grave) field.Graveyard.Add(card);
            else if (location == CardLocation.Removed) field.Banished.Add(card);
            else if (location == CardLocation.MonsterZone)
            {
                int slot = Array.FindIndex(field.MonsterZone, value => value == null);
                Require(slot >= 0, "No open monster zone");
                card.Sequence = slot;
                field.MonsterZone[slot] = card;
            }
            else if (location == CardLocation.SpellZone)
            {
                int slot = Array.FindIndex(field.SpellZone, value => value == null);
                Require(slot >= 0, "No open spell/trap zone");
                card.Sequence = slot;
                field.SpellZone[slot] = card;
            }
            if (controller == 0 && MainDeck.Contains(id))
            {
                typeof(ClientField).GetMethod("TrackRemoveFromDeck", Flags).Invoke(Bot, new object[] { id });
                if (Bot.Deck.Count > 0) Bot.Deck.RemoveAt(Bot.Deck.Count - 1);
            }
            return card;
        }

        internal void Chain(ClientCard card, bool resolving)
        {
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.CurrentChain.Add(card);
            Duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, Desc(card.Id, 0)));
            Duel.LastChainPlayer = card.Controller;
            Duel.LastChainLocation = card.Location;
            Duel.SolvingChainIndex = resolving ? 1 : 0;
        }

        internal IList<ClientCard> Select(int hint, int min, int max, params ClientCard[] offered)
        {
            IList<ClientCard> selected = AI.OnSelectCard(offered, min, max, hint, false);
            Require(selected != null && selected.Count >= min && selected.Count <= max,
                "Selection count violated bounds");
            Require(selected.Distinct().Count() == selected.Count && selected.All(offered.Contains),
                "Selection returned a card outside the legal offer");
            return selected;
        }

        internal ClientCard Select(int hint, params ClientCard[] offered)
        {
            return Select(hint, 1, 1, offered)[0];
        }

        internal void EndChain()
        {
            AI.OnChainEnd();
            Duel.LastChainPlayer = -1;
            Duel.LastChainLocation = 0;
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.ChainTargets.Clear();
            Duel.LastChainTargets.Clear();
            Duel.ChainTargetOnly.Clear();
            Duel.SolvingChainIndex = 0;
            Duel.NegatedChainIndexList.Clear();
            Duel.SummoningCards.Clear();
        }

        internal ClientCard SelectIdle(params KeyValuePair<ClientCard, int>[] offers)
        {
            MainPhase main = new MainPhase { CanEndPhase = true };
            for (int i = 0; i < offers.Length; ++i)
            {
                ClientCard card = offers[i].Key;
                int description = offers[i].Value;
                main.ActivableIndexes.Add(main.ActivableCards.Count);
                main.ActivableCards.Add(card);
                main.ActivableDescs.Add(description);
            }
            Duel.MainPhase = main;
            MainPhaseAction action = AI.OnSelectIdleCmd(main);
            Require(action.Action == MainPhaseAction.MainAction.Activate,
                "Idle scheduler did not choose an activation");
            Require(action.Index >= 0 && action.Index < offers.Length,
                "Idle scheduler returned an invalid activation index");
            return offers[action.Index].Key;
        }

        internal ClientCard Extra(int id)
        {
            return Bot.ExtraDeck.First(c => c.IsCode(id));
        }

        internal void Move(ClientCard card, CardLocation destination, bool faceDown = false)
        {
            int previousController = card.Controller;
            int previousLocation = (int)card.Location;
            if (card.Location == CardLocation.Hand) Bot.Hand.Remove(card);
            else if (card.Location == CardLocation.Grave) Bot.Graveyard.Remove(card);
            else if (card.Location == CardLocation.Removed) Bot.Banished.Remove(card);
            else if (card.Location == CardLocation.Extra) Bot.ExtraDeck.Remove(card);
            else if (card.Location == CardLocation.MonsterZone) Bot.MonsterZone[card.Sequence] = null;
            else if (card.Location == CardLocation.SpellZone) Bot.SpellZone[card.Sequence] = null;

            card.LastLocation = card.Location;
            card.Location = destination;
            card.Position = (int)(faceDown ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack);
            if (destination == CardLocation.Hand) Bot.Hand.Add(card);
            else if (destination == CardLocation.Grave) Bot.Graveyard.Add(card);
            else if (destination == CardLocation.Removed) Bot.Banished.Add(card);
            else if (destination == CardLocation.Extra) Bot.ExtraDeck.Add(card);
            else if (destination == CardLocation.MonsterZone)
            {
                int slot = Array.FindIndex(Bot.MonsterZone, value => value == null);
                Require(slot >= 0, "No open monster zone");
                card.Sequence = slot;
                Bot.MonsterZone[slot] = card;
            }
            else if (destination == CardLocation.SpellZone)
            {
                int slot = Array.FindIndex(Bot.SpellZone, value => value == null);
                Require(slot >= 0, "No open spell/trap zone");
                card.Sequence = slot;
                Bot.SpellZone[slot] = card;
            }
            Executor.OnMove(card, previousController, previousLocation,
                card.Controller, (int)destination);
        }
    }

    private static ClientCard Card(int id, CardLocation location, bool faceDown = false)
    {
        int position = (int)(faceDown ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack);
        ClientCard card = new ClientCard(id, location, 0, position) { Controller = 0 };
        Require(card.Data != null, "Missing database card " + id);
        foreach (string name in new[] { "Type", "Level", "Race", "Attribute", "Attack", "Defense" })
        {
            object value = card.Data.GetType().GetProperty(name, Flags).GetValue(card.Data, null);
            typeof(ClientCard).GetProperty(name, Flags).SetValue(card, value, null);
        }
        Set(card, "BaseAttack", card.Attack);
        Set(card, "BaseDefense", card.Defense);
        return card;
    }

    private static void Set(ClientCard card, string property, int value)
    {
        typeof(ClientCard).GetProperty(property, Flags).SetValue(card, value, null);
    }

    private static void SetPrivate(object target, string field, object value)
    {
        target.GetType().GetField(field, Flags).SetValue(target, value);
    }

    private static int Desc(int id, int offset)
    {
        return id * 16 + offset;
    }

    private static KeyValuePair<ClientCard, int> Offer(ClientCard card, int offset)
    {
        return new KeyValuePair<ClientCard, int>(card, Desc(card.Id, offset));
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Is(ClientCard actual, int id, string detail)
    {
        Require(actual != null && actual.Id == id,
            detail + "; expected " + id + ", got " + (actual == null ? "null" : actual.Id.ToString()));
    }

    private static void Has(IList<ClientCard> actual, int id, string detail)
    {
        Require(actual.Any(c => c.Id == id), detail + "; missing " + id);
    }

    private static Dictionary<string, object> Snapshot(
        Fixture fixture, int immediateActivations, int conditionalEffects,
        int floodgateCoverage, string limit)
    {
        return new Dictionary<string, object>
        {
            { "monsters", fixture.Bot.GetMonsters().Select(c => c.Id + ":" + c.Position).ToArray() },
            { "spells", fixture.Bot.GetSpells().Select(c => c.Id + ":" + c.Position).ToArray() },
            { "graveyard", fixture.Bot.Graveyard.Select(c => c.Id).OrderBy(id => id).ToArray() },
            { "banished", fixture.Bot.Banished.Select(c => c.Id).OrderBy(id => id).ToArray() },
            { "hand", fixture.Bot.Hand.Select(c => c.Id).OrderBy(id => id).ToArray() },
            { "lifePoints", fixture.Bot.LifePoints },
            { "immediatelyUsableActivations", immediateActivations },
            { "conditionalEffects", conditionalEffects },
            { "floodgateCoverage", floodgateCoverage },
            { "limit", limit }
        };
    }

    private static void Run(string name, Action action)
    {
        Stopwatch watch = Stopwatch.StartNew();
        bool passed = false;
        string detail = "passed";
        try
        {
            action();
            passed = true;
        }
        catch (Exception error)
        {
            detail = (error.InnerException ?? error).Message;
        }
        Results.Add(new Dictionary<string, object>
        {
            { "name", name },
            { "passed", passed },
            { "elapsedMs", watch.ElapsedMilliseconds },
            { "detail", detail }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name + ": " + detail);
    }

    private static Fixture ExecuteLevOpening()
    {
        Fixture f = new Fixture();
        ClientCard lev = f.Add(Lev, CardLocation.Hand);
        f.Add(Ash, CardLocation.Hand);
        f.Add(MaxxC, CardLocation.Hand);
        f.Add(Droll, CardLocation.Hand);
        f.Add(Veiler, CardLocation.Hand);

        Require(f.AI.OnSelectEffectYn(lev, Desc(Lev, 0)), "Lev activation was rejected");
        f.Move(lev, CardLocation.SpellZone);
        f.Chain(lev, true);
        ClientCard apkallone = f.Extra(Apkallone);
        Is(f.Select(HintMsg.ToGrave, apkallone, f.Extra(Evil), f.Extra(Construct)),
            Apkallone, "Lev did not begin the primary route");
        f.Move(apkallone, CardLocation.Grave);
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(apkallone, Desc(Apkallone, 1)),
            "Apkallone grave trigger was rejected");
        f.Chain(apkallone, true);
        Is(f.Select(HintMsg.AddToHand, Card(Squamata, CardLocation.Deck),
            Card(Wendi, CardLocation.Deck), Card(Schism, CardLocation.Deck)),
            Squamata, "Apkallone did not search the primary-route Squamata");
        ClientCard squamata = f.Add(Squamata, CardLocation.Hand);
        Is(f.Select(HintMsg.Discard, f.Bot.Hand.ToArray()), Squamata,
            "Apkallone did not discard Squamata by effect");
        f.Move(squamata, CardLocation.Grave);
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(squamata, Desc(Squamata, 1)),
            "Squamata grave trigger was rejected");
        f.Chain(squamata, true);
        Is(f.Select(HintMsg.ToGrave, Card(Grysta, CardLocation.Deck),
            Card(Hedgehog, CardLocation.Deck), Card(Wendi, CardLocation.Deck)),
            Grysta, "Squamata did not send Tohushaddoll Grysta");
        ClientCard tohushaddoll = f.Add(Grysta, CardLocation.Grave);
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(tohushaddoll, Desc(Grysta, 1)),
            "Tohushaddoll Grysta fusion trigger was rejected");
        f.Chain(tohushaddoll, true);
        ClientCard mesh = f.Extra(Mesh);
        Is(f.Select(HintMsg.SpSummon, mesh, f.Extra(Construct), f.Extra(Winda)),
            Mesh, "Tohushaddoll Grysta did not choose Meshachrer");
        IList<ClientCard> openingMaterials = f.Select(HintMsg.FusionMaterial, 3, 3,
            apkallone, squamata, tohushaddoll);
        Require(openingMaterials.Count == 3, "Meshachrer did not use exactly three materials");
        foreach (ClientCard material in openingMaterials) f.Move(material, CardLocation.Removed);
        f.Move(mesh, CardLocation.MonsterZone);
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)), "Meshachrer search was rejected");
        f.Bot.LifePoints -= 800;
        f.Chain(mesh, true);
        Is(f.Select(HintMsg.AddToHand, Card(Void, CardLocation.Deck),
            Card(Wendi, CardLocation.Deck), Card(Schism, CardLocation.Deck)),
            Void, "Meshachrer did not plan the future Wendi reveal for Void");
        ClientCard meshSearch = f.Add(Void, CardLocation.Hand);
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(lev, Desc(Lev, 1)),
            "Lev stopped before the Construct continuation");
        f.Chain(lev, true);
        Is(f.Select(HintMsg.Release, mesh), Mesh, "Lev did not tribute Meshachrer");
        f.Move(mesh, CardLocation.Grave);
        ClientCard construct = f.Extra(Construct);
        Is(f.Select(HintMsg.SpSummon, construct, f.Extra(Winda)), Construct,
            "Lev missed Construct after Void established the continuation");
        f.Move(construct, CardLocation.MonsterZone);
        construct.Position = (int)f.Executor.OnSelectPosition(Construct,
            new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence });
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(construct, Desc(Construct, 0)),
            "Construct send effect was rejected");
        f.Chain(construct, true);
        Is(f.Select(HintMsg.ToGrave, Card(Hedgehog, CardLocation.Deck),
            Card(Wendi, CardLocation.Deck), Card(Resh, CardLocation.Deck)),
            Hedgehog, "Construct did not prepare the Wendi search");
        ClientCard hedgehog = f.Add(Hedgehog, CardLocation.Grave);
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(hedgehog, Desc(Hedgehog, 1)),
            "Hedgehog search was rejected");
        f.Chain(hedgehog, true);
        Is(f.Select(HintMsg.AddToHand, Card(Wendi, CardLocation.Deck),
            Card(Squamata, CardLocation.Deck)), Wendi,
            "Hedgehog did not search the WIND material");
        ClientCard wendi = f.Add(Wendi, CardLocation.Hand);
        f.EndChain();

        ClientCard voidCard = meshSearch;
        Require(f.AI.OnSelectEffectYn(voidCard, Desc(Void, 0)), "Void activation was rejected");
        f.Move(voidCard, CardLocation.SpellZone);
        f.Chain(voidCard, true);
        Is(f.Select(HintMsg.Confirm, wendi), Wendi, "Void did not reveal the searched Wendi");
        IList<ClientCard> voidSearch = f.Select(HintMsg.AddToHand, 2, 2,
            Card(ElFusion, CardLocation.Deck), Card(Schism, CardLocation.Deck),
            Card(Lev, CardLocation.Deck), Card(Squamata, CardLocation.Deck));
        Has(voidSearch, ElFusion, "Void missed El Shaddoll Fusion");
        Has(voidSearch, Schism, "Void missed Shaddoll Schism");
        ClientCard elFusion = f.Add(ElFusion, CardLocation.Hand);
        ClientCard schism = f.Add(Schism, CardLocation.Hand);
        ClientCard voidCost = f.Select(HintMsg.Discard, f.Bot.Hand.ToArray());
        Require(!voidCost.IsCode(Wendi, ElFusion, Schism),
            "Void discarded a required combo piece instead of the supplied non-engine cost");
        f.Move(voidCost, CardLocation.Grave);
        f.Move(voidCard, CardLocation.Grave);
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(elFusion, Desc(ElFusion, 0)),
            "El Shaddoll Fusion continuation was rejected");
        f.Move(elFusion, CardLocation.SpellZone);
        f.Chain(elFusion, true);
        ClientCard wendikuruhu = f.Extra(Wendikuruhu);
        Is(f.Select(HintMsg.SpSummon, wendikuruhu, f.Extra(Winda), f.Extra(Construct)),
            Wendikuruhu, "El Shaddoll Fusion missed Wendikuruhu");
        IList<ClientCard> controlMaterials = f.Select(HintMsg.FusionMaterial, 2, 2,
            construct, wendi);
        Has(controlMaterials, Construct, "Control Fusion did not use Construct");
        Has(controlMaterials, Wendi, "Control Fusion did not use Wendi");
        foreach (ClientCard material in controlMaterials) f.Move(material, CardLocation.Grave);
        f.Move(elFusion, CardLocation.Grave);
        f.Move(wendikuruhu, CardLocation.MonsterZone);
        wendikuruhu.Position = (int)CardPosition.FaceUpDefence;
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(wendi, Desc(Wendi, 1)), "Wendi setup trigger was rejected");
        f.Chain(wendi, true);
        Is(f.Select(HintMsg.SpSummon, Card(Ariel, CardLocation.Deck),
            Card(Hedgehog, CardLocation.Deck), Card(Squamata, CardLocation.Deck)),
            Ariel, "Wendi did not set Ariel for the control line");
        ClientCard ariel = f.Add(Ariel, CardLocation.MonsterZone, 0, true);
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(construct, Desc(Construct, 2)),
            "Construct recovery trigger was rejected");
        f.Chain(construct, true);
        Is(f.Select(HintMsg.AddToHand, schism, elFusion), ElFusion,
            "Construct did not recover El Shaddoll Fusion");
        f.Move(elFusion, CardLocation.Hand);
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(wendikuruhu, Desc(Wendikuruhu, 0)),
            "Wendikuruhu did not continue into the prepared Flip body");
        f.Chain(wendikuruhu, true);
        Is(f.Select(HintMsg.PosChange, ariel), Ariel, "Wendikuruhu did not flip Ariel");
        ariel.Position = (int)CardPosition.FaceUpDefence;
        f.EndChain();

        Require(f.AI.OnSelectEffectYn(ariel, Desc(Ariel, 0)), "Ariel revival was rejected");
        f.Chain(ariel, true);
        Is(f.Select(HintMsg.SpSummon, squamata), Squamata,
            "Ariel did not recover the banished Squamata");
        f.Move(squamata, CardLocation.MonsterZone);
        squamata.Position = (int)f.Executor.OnSelectPosition(Squamata,
            new[] { CardPosition.FaceUpDefence, CardPosition.FaceDownDefence });
        f.EndChain();

        f.Move(elFusion, CardLocation.SpellZone, true);
        f.Move(schism, CardLocation.SpellZone, true);

        LevComboEvidence["levPlusCost"] = Snapshot(f, 3, 2, 1,
            "Control endboard: Wendikuruhu, Ariel and face-down Squamata; Lev remains face-up, while El Shaddoll Fusion and Schism are set. The face-down Flip body makes Wendikuruhu's position-change interaction legal instead of merely displayed on the board.");
        return f;
    }

    private static void Decisions()
    {
        Run("Lev defaults to Apkallone instead of a fixed irrelevant dump", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            f.Chain(lev, true);
            Is(f.Select(HintMsg.ToGrave, Card(Apkallone, CardLocation.Extra),
                Card(Construct, CardLocation.Extra), Card(Perfume, CardLocation.Extra)),
                Apkallone, "Lev did not choose its search-and-discard setup");
        });

        Run("Lev chooses Perfume Dancer only for a meaningful battle reduction", () =>
        {
            Fixture f = new Fixture();
            ClientCard threat = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Duel.Turn = 3;
            Set(threat, "BaseDefense", 2500);
            f.Add(Squamata, CardLocation.MonsterZone);
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            f.Chain(lev, true);
            Is(f.Select(HintMsg.ToGrave, Card(Apkallone, CardLocation.Extra),
                Card(Perfume, CardLocation.Extra)), Perfume,
                "Lev ignored the available battle solution");
        });

        Run("Lev keeps its search when Perfume cannot change a battle", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 3;
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Chain(f.Add(Lev, CardLocation.SpellZone), true);
            Is(f.Select(HintMsg.ToGrave, Card(Perfume, CardLocation.Extra),
                Card(Apkallone, CardLocation.Extra)), Apkallone, "No attacker could use Perfume");
        });

        Run("Lev sends Meshachrer when the primary route is unavailable and revival is live", () =>
        {
            Fixture f = new Fixture();
            f.Add(Squamata, CardLocation.Grave);
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            f.Chain(lev, true);
            Is(f.Select(HintMsg.ToGrave, Card(Construct, CardLocation.Extra),
                Card(Mesh, CardLocation.Extra)), Mesh,
                "Lev missed Meshachrer revival value");
        });

        Run("Lev falls back to Infernoid Evil when Apkallone is unavailable", () =>
        {
            Fixture f = new Fixture();
            f.Add(Wendi, CardLocation.Hand);
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            f.Chain(lev, true);
            Is(f.Select(HintMsg.ToGrave, Card(Construct, CardLocation.Extra),
                Card(Evil, CardLocation.Extra)), Evil,
                "Lev missed the available Evil-to-Void fallback");
        });

        Run("Lev can use its tribute effect after resolving its activation effect", () =>
        {
            Fixture f = new Fixture();
            ClientCard openingLev = f.Add(Lev, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(openingLev, 0), "Lev activation effect was rejected");
            f.Add(Construct, CardLocation.MonsterZone);
            ClientCard faceupLev = f.Add(Lev, CardLocation.SpellZone);
            Require(f.AI.OnSelectEffectYn(faceupLev, Desc(Lev, 1)),
                "The Shaddoll-only lock incorrectly blocked Lev's own second effect");
        });

        Run("Idle scheduler starts Lev before an independent Void line", () =>
        {
            Fixture f = new Fixture();
            ClientCard voidCard = f.Add(Void, CardLocation.Hand);
            ClientCard lev = f.Add(Lev, CardLocation.Hand);
            f.Add(Grysta, CardLocation.Hand);
            Is(f.SelectIdle(Offer(voidCard, 0), Offer(lev, 0)), Lev,
                "Idle scheduler spent Void before committing the Lev starter");
        });

        Run("Idle scheduler preserves Mesh search then Void then Lev tribute", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            ClientCard mesh = f.Add(Mesh, CardLocation.MonsterZone);
            ClientCard elFusion = f.Add(ElFusion, CardLocation.Hand);
            f.Add(Grysta, CardLocation.Hand);

            Is(f.SelectIdle(Offer(elFusion, 0), Offer(lev, 1), Offer(mesh, 1)), Mesh,
                "Idle scheduler tributed Mesh or fused before taking its search");

            ClientCard voidCard = f.Add(Void, CardLocation.Hand);
            f.Chain(mesh, true);
            f.Executor.OnMove(voidCard, 0, (int)CardLocation.Deck,
                0, (int)CardLocation.Hand);
            f.EndChain();
            Is(f.SelectIdle(Offer(elFusion, 0), Offer(lev, 1), Offer(voidCard, 0),
                Offer(mesh, 1)), Void,
                "Idle scheduler skipped the searched Void setup");

            Is(f.SelectIdle(Offer(elFusion, 0), Offer(lev, 1), Offer(voidCard, 0),
                Offer(mesh, 1)), Lev,
                "Idle scheduler fused before Lev converted Mesh into Construct");
        });

        Run("Lev completes the committed Mesh conversion under Maxx C", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            f.Add(Mesh, CardLocation.MonsterZone);
            SetPrivate(f.Executor, "_specialSummonsThisTurn", 1);
            IList<int> resolved = (IList<int>)typeof(DefaultExecutor)
                .GetField("enemyResolvedEffectIdList", Flags).GetValue(f.Executor);
            resolved.Add(MaxxC);
            Require(f.AI.OnSelectEffectYn(lev, Desc(Lev, 1)),
                "Maxx C made the committed route end on a spent Meshachrer");
        });

        Run("Each Meshachrer copy keeps its script-level soft search", () =>
        {
            Fixture f = new Fixture();
            f.Add(Grysta, CardLocation.Hand);
            ClientCard first = f.Add(Mesh, CardLocation.MonsterZone);
            ClientCard second = f.Add(Mesh, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(first, Desc(Mesh, 1)),
                "The first Meshachrer copy rejected its search");
            Require(f.AI.OnSelectEffectYn(second, Desc(Mesh, 1)),
                "The executor fabricated a hard once-per-turn across two Meshachrer copies");
        });

        Run("Opening Void cannot jump ahead of the live Mesh search", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            ClientCard mesh = f.Add(Mesh, CardLocation.MonsterZone);
            ClientCard voidCard = f.Add(Void, CardLocation.Hand);
            f.Add(Grysta, CardLocation.Hand);

            Is(f.SelectIdle(Offer(voidCard, 0), Offer(lev, 1), Offer(mesh, 1)), Mesh,
                "Opening Void resolved before Meshachrer secured the route search");
        });

        Run("Quick Fusion cannot consume Mesh before Lev tribute resolves", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            lev.Position = (int)CardPosition.FaceUpAttack;
            f.Add(Mesh, CardLocation.MonsterZone);
            f.Add(Wendi, CardLocation.Hand);
            ClientCard elFusion = f.Add(ElFusion, CardLocation.Hand);
            ClientCard cartesia = f.Add(Cartesia, CardLocation.MonsterZone);
            ClientCard faimena = f.Add(Faimena, CardLocation.Hand);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);

            Require(!f.AI.OnSelectEffectYn(elFusion, Desc(ElFusion, 0)),
                "El Shaddoll Fusion consumed Mesh before Lev tribute");
            Require(!f.AI.OnSelectEffectYn(cartesia, Desc(Cartesia, 0)),
                "Cartesia consumed Mesh before Lev tribute");
            Require(!f.AI.OnSelectEffectYn(faimena, Desc(Faimena, 0)),
                "Faimena consumed Mesh before Lev tribute");
        });

        Run("El Fusion waits for Hedgehog to finish the Wendi search", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            ClientCard voidCard = f.Add(Void, CardLocation.SpellZone);
            ClientCard elFusion = f.Add(ElFusion, CardLocation.Hand);
            ClientCard schism = f.Add(Schism, CardLocation.Hand);
            f.Chain(voidCard, true);
            f.Executor.OnMove(elFusion, 0, (int)CardLocation.Deck,
                0, (int)CardLocation.Hand);
            f.Executor.OnMove(schism, 0, (int)CardLocation.Deck,
                0, (int)CardLocation.Hand);
            f.EndChain();

            ClientCard construct = f.Add(Construct, CardLocation.MonsterZone);
            ClientCard hedgehog = f.Add(Hedgehog, CardLocation.Deck);
            f.Chain(construct, true);
            f.Executor.OnMove(hedgehog, 0, (int)CardLocation.Deck,
                0, (int)CardLocation.Grave);
            f.Add(Grysta, CardLocation.Hand);

            Require((bool)typeof(Shaddoll_2025Executor)
                .GetField("_waitingForLevWendi", Flags).GetValue(f.Executor),
                "Construct send did not arm the Wendi-search wait state");

            Require(!f.AI.OnSelectEffectYn(elFusion, Desc(ElFusion, 0)),
                "El Fusion activated before Hedgehog could search Wendi after early Void advanced the route state");
        });

        Run("Grave trigger order chain-blocks Blue-Eyes Spirit Dragon", () =>
        {
            Fixture f = new Fixture();
            f.Add(BlueEyesSpiritDragon, CardLocation.MonsterZone, 1);
            ClientCard squamata = f.Add(Squamata, CardLocation.Grave);
            ClientCard tohushaddoll = f.Add(Grysta, CardLocation.Grave);
            IList<ClientCard> offered = new[] { squamata, tohushaddoll };
            int selected = f.AI.OnSelectChain(offered,
                new[] { Desc(Squamata, 1), Desc(Grysta, 1) },
                new[] { true, true });

            Is(offered[selected], Grysta,
                "Spirit Dragon was allowed to negate the core Grysta Fusion continuation");
        });

        Run("Lev route preserves the hand Shaddoll needed to activate searched Void", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            ClientCard apkallone = f.Extra(Apkallone);
            f.Chain(lev, true);
            f.Move(apkallone, CardLocation.Grave);

            ClientCard squamata = f.Add(Squamata, CardLocation.Hand);
            f.Chain(apkallone, true);
            f.Move(squamata, CardLocation.Grave);

            ClientCard tohushaddoll = f.Add(Grysta, CardLocation.Grave);
            f.Chain(squamata, true);
            f.Executor.OnMove(tohushaddoll, 0, (int)CardLocation.Deck,
                0, (int)CardLocation.Grave);

            ClientCard wendi = f.Add(Wendi, CardLocation.Hand);
            ClientCard mesh = f.Extra(Mesh);
            f.Chain(tohushaddoll, true);
            Is(f.Select(HintMsg.SpSummon, mesh), Mesh,
                "Tohushaddoll Grysta did not choose Meshachrer");
            IList<ClientCard> materials = f.Select(HintMsg.FusionMaterial, 3, 3,
                apkallone, squamata, tohushaddoll, wendi);
            Require(materials.Contains(apkallone) && materials.Contains(squamata) &&
                materials.Contains(tohushaddoll),
                "Meshachrer did not consume the three prepared grave materials");
            Require(!materials.Contains(wendi),
                "Meshachrer consumed the hand Shaddoll required to reveal for Void");
        });

        Run("Early Void resolution preserves Wendi and selects El Fusion plus Schism", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            ClientCard apkallone = f.Extra(Apkallone);
            f.Chain(lev, true);
            f.Move(apkallone, CardLocation.Grave);
            ClientCard squamata = f.Add(Squamata, CardLocation.Hand);
            f.Chain(apkallone, true);
            f.Move(squamata, CardLocation.Grave);
            ClientCard tohushaddoll = f.Add(Grysta, CardLocation.Grave);
            f.Chain(squamata, true);
            f.Executor.OnMove(tohushaddoll, 0, (int)CardLocation.Deck,
                0, (int)CardLocation.Grave);
            ClientCard mesh = f.Add(Mesh, CardLocation.MonsterZone);
            f.Chain(tohushaddoll, true);
            f.Executor.OnMove(mesh, 0, (int)CardLocation.Extra,
                0, (int)CardLocation.MonsterZone);
            ClientCard voidCard = f.Add(Void, CardLocation.Hand);
            f.Chain(mesh, true);
            f.Executor.OnMove(voidCard, 0, (int)CardLocation.Deck,
                0, (int)CardLocation.Hand);
            f.EndChain();

            ClientCard wendi = f.Add(Wendi, CardLocation.Hand);
            ClientCard expendable = f.Add(Droll, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(voidCard, Desc(Void, 0)),
                "Searched Void rejected the live Wendi reveal");
            f.Move(voidCard, CardLocation.SpellZone);
            f.Chain(voidCard, true);
            Is(f.Select(HintMsg.Confirm, wendi), Wendi,
                "Void did not reveal the preserved Wendi");

            // Reproduce the repeated SelectUnselect packets: after the first
            // selection, the resolving chain owner can no longer be queried.
            f.Duel.SolvingChainIndex = 0;
            f.Duel.CurrentChain.Clear();
            Is(f.Select(HintMsg.AddToHand, Card(ElFusion, CardLocation.Deck),
                Card(Schism, CardLocation.Deck), Card(Fusion, CardLocation.Deck),
                Card(Resh, CardLocation.Deck)), Schism,
                "Void did not take Schism first from a repeated subgroup prompt");
            Is(f.Select(HintMsg.AddToHand, Card(ElFusion, CardLocation.Deck),
                Card(Fusion, CardLocation.Deck), Card(Resh, CardLocation.Deck)), ElFusion,
                "Void fell back to the first legal Spell instead of El Shaddoll Fusion");
            Is(f.Select(HintMsg.Discard, wendi, expendable), Droll,
                "Void discarded the unique Wendi before Lev could reach Construct");
        });

        Run("Lev plus four non-engine cards reaches the recorded Combo Sheet board", () =>
        {
            Fixture f = ExecuteLevOpening();
            Require(f.Bot.GetMonsters().Any(c => c.IsCode(Wendikuruhu) && c.IsDefense()),
                "Full continuation did not retain Wendikuruhu");
            Require(f.Bot.GetMonsters().Any(c => c.IsCode(Ariel) && c.IsFaceup()),
                "Full continuation did not flip Ariel");
            Require(f.Bot.GetMonsters().Any(c => c.IsCode(Squamata) && c.IsFacedown()),
                "Full continuation did not preserve Squamata as Wendikuruhu's Flip fuel");
            Require(f.Bot.GetSpells().Any(c => c.IsCode(ElFusion) && c.IsFacedown()),
                "Full continuation did not set the recovered El Shaddoll Fusion");
            Require(f.Bot.GetSpells().Any(c => c.IsCode(Schism) && c.IsFacedown()),
                "Full continuation did not preserve and set Schism");
            Require(f.Bot.GetSpells().Any(c => c.IsCode(Lev) && c.IsFaceup()),
                "Full continuation did not retain face-up Lev");
            Require(new[] { Construct, Wendi, Hedgehog, Mesh }
                .All(id => f.Bot.Graveyard.Any(c => c.IsCode(id))),
                "Full continuation did not record its spent engine resources");
            Require(!f.Bot.ExtraDeck.Any(c => c.IsCode(LinkConstruct)),
                "Game-one Extra Deck unexpectedly contained the sided Link continuation");
        });

        Run("Interrupted Lev routes recalculate from the legal offers", () =>
        {
            Fixture f = new Fixture();
            f.Add(Lev, CardLocation.SpellZone);
            f.Add(Grysta, CardLocation.Hand);
            ClientCard mesh = f.Add(Mesh, CardLocation.MonsterZone);
            f.Chain(mesh, true);
            Is(f.Select(HintMsg.AddToHand, Card(ElFusion, CardLocation.Deck),
                Card(Wendi, CardLocation.Deck), Card(Schism, CardLocation.Deck)),
                ElFusion, "Missing Void did not produce the legal Fusion fallback");

            Fixture noMesh = new Fixture();
            noMesh.Add(Lev, CardLocation.SpellZone);
            ClientCard tohushaddoll = noMesh.Add(Grysta, CardLocation.Grave);
            noMesh.Chain(tohushaddoll, true);
            Is(noMesh.Select(HintMsg.SpSummon, Card(Construct, CardLocation.Extra),
                Card(Winda, CardLocation.Extra)), Construct,
                "Missing Meshachrer did not produce a legal alternate Fusion");
        });

        Run("Fusion Deployment remains a legal Cartesia extender under Lev's lock", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(lev, 0), "Lev activation effect was rejected");
            ClientCard deployment = f.Add(6498706, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(deployment, 0),
                "Lev's Extra Deck lock incorrectly blocked a Deck summon");
            ClientCard cartesia = f.Add(95515789, CardLocation.MonsterZone);
            f.Chain(cartesia, true);
            Is(f.Select(HintMsg.SpSummon, Card(24915933, CardLocation.Extra),
                Card(Construct, CardLocation.Extra)), Construct,
                "Cartesia selected a non-Shaddoll Fusion under Lev's lock");
        });

        Run("Void search obeys different card types and prepares Lev plus Schism", () =>
        {
            Fixture f = new Fixture();
            ClientCard card = f.Add(Void, CardLocation.SpellZone);
            SetPrivate(f.Executor, "_voidRevealedType", CardType.Monster);
            f.Chain(card, true);
            IList<ClientCard> selected = f.Select(HintMsg.AddToHand, 2, 2,
                Card(Lev, CardLocation.Deck), Card(Schism, CardLocation.Deck),
                Card(Squamata, CardLocation.Deck));
            Has(selected, Lev, "Void failed to choose the Spell type");
            Has(selected, Schism, "Void failed to choose the Trap type");
        });

        Run("Logged Void opening cannot be hijacked by our own Quick Fusions", () =>
        {
            Fixture f = new Fixture();
            ClientCard voidCard = f.Add(Void, CardLocation.Hand);
            f.Add(Armageddon, CardLocation.Hand);
            ClientCard squamata = f.Add(Squamata, CardLocation.Hand);
            ClientCard faimena = f.Add(Faimena, CardLocation.Hand);
            ClientCard elFusion = f.Add(ElFusion, CardLocation.Hand);

            Require(f.AI.OnSelectEffectYn(voidCard, Desc(Void, 0)),
                "Void rejected the recorded opening hand");
            f.Move(voidCard, CardLocation.SpellZone);
            f.Chain(voidCard, false);
            Is(f.Select(HintMsg.Confirm, squamata), Squamata,
                "Void did not reveal Squamata in the recorded opening");
            Require(!f.AI.OnSelectEffectYn(elFusion, Desc(ElFusion, 0)),
                "El Shaddoll Fusion chained over our unresolved Void setup");
            Require(!f.AI.OnSelectEffectYn(faimena, Desc(Faimena, 0)),
                "Faimena chained over our unresolved Void setup");

            f.Duel.SolvingChainIndex = 1;
            IList<ClientCard> search = f.Select(HintMsg.AddToHand, 2, 2,
                Card(Lev, CardLocation.Deck), Card(Schism, CardLocation.Deck),
                Card(Fusion, CardLocation.Deck), Card(Resh, CardLocation.Deck));
            Has(search, Lev, "The logged Void opening missed Lev Shaddoll Fusion");
            Has(search, Schism, "The logged Void opening missed Shaddoll Schism");
        });

        Run("Shaddoll monster plus Void values its discard and revives that body", () =>
        {
            Fixture f = new Fixture();
            ClientCard beast = f.Add(Beast, CardLocation.Hand);
            ClientCard voidCard = f.Add(Void, CardLocation.Hand);
            f.Add(Armageddon, CardLocation.Hand);

            Require(f.AI.OnSelectEffectYn(voidCard, Desc(Void, 0)),
                "Void rejected the opening Shaddoll monster reveal");
            f.Move(voidCard, CardLocation.SpellZone);
            f.Chain(voidCard, true);
            Is(f.Select(HintMsg.Confirm, beast), Beast,
                "Void did not reveal the opening Shaddoll monster");
            IList<ClientCard> search = f.Select(HintMsg.AddToHand, 2, 2,
                Card(Lev, CardLocation.Deck), Card(Schism, CardLocation.Deck),
                Card(ElFusion, CardLocation.Deck), Card(Squamata, CardLocation.Deck));
            Has(search, Lev, "Void did not search Lev Shaddoll Fusion");
            Has(search, Schism, "Void did not preserve the Schism branch");
            ClientCard lev = f.Add(Lev, CardLocation.Hand);
            f.Add(Schism, CardLocation.Hand);
            Is(f.Select(HintMsg.Discard, f.Bot.Hand.ToArray()), Beast,
                "Void did not value Beast's GY draw and later revival over a redundant starter");
            f.Move(beast, CardLocation.Grave);
            f.Move(voidCard, CardLocation.Grave);
            f.EndChain();

            Require(f.AI.OnSelectEffectYn(beast, Desc(Beast, 1)),
                "The Shaddoll discarded by Void did not keep its GY trigger");
            f.Chain(beast, true);
            f.EndChain();

            Require(f.AI.OnSelectEffectYn(lev, Desc(Lev, 0)),
                "The searched Lev starter was rejected");
            f.Move(lev, CardLocation.SpellZone);
            ClientCard mesh = f.Add(Mesh, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)),
                "Meshachrer search was rejected in the Void opening");
            f.Chain(mesh, true);
            Is(f.Select(HintMsg.AddToHand, Card(Void, CardLocation.Deck),
                Card(ElFusion, CardLocation.Deck), Card(Wendi, CardLocation.Deck)), ElFusion,
                "Meshachrer searched a spent second Void instead of El Shaddoll Fusion");
            f.Add(ElFusion, CardLocation.Hand);
            f.EndChain();

            Require(f.AI.OnSelectEffectYn(lev, Desc(Lev, 1)),
                "Lev did not convert Meshachrer after the El Fusion search");
            f.Chain(lev, true);
            Is(f.Select(HintMsg.Release, mesh), Mesh,
                "Lev did not tribute Meshachrer in the Void route");
            f.Move(mesh, CardLocation.Grave);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Construct), f.Extra(Winda)), Construct,
                "Lev did not summon Construct in the Void route");
            f.EndChain();

            Require(f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 2)),
                "Meshachrer did not activate its Graveyard revival");
            f.Chain(mesh, true);
            Is(f.Select(HintMsg.SpSummon, beast, Card(Squamata, CardLocation.Grave)), Beast,
                "Meshachrer did not remember and revive the Shaddoll discarded by Void");

            Fixture preserve = new Fixture();
            ClientCard preserveVoid = preserve.Add(Void, CardLocation.SpellZone);
            preserve.Add(Lev, CardLocation.SpellZone);
            preserve.Add(Construct, CardLocation.MonsterZone);
            ClientCard wendi = preserve.Add(Wendi, CardLocation.Hand);
            ClientCard elFusion = preserve.Add(ElFusion, CardLocation.Hand);
            ClientCard schism = preserve.Add(Schism, CardLocation.Hand);
            ClientCard expendable = preserve.Add(Armageddon, CardLocation.Hand);
            preserve.Chain(preserveVoid, true);
            Is(preserve.Select(HintMsg.Discard, wendi, elFusion, schism, expendable), Armageddon,
                "Void forced a Shaddoll discard instead of preserving the live continuation");
        });

        Run("Void trap reveal finds Wendi plus El Fusion for the Lev continuation", () =>
        {
            Fixture f = new Fixture();
            f.Add(Lev, CardLocation.SpellZone);
            f.Add(Mesh, CardLocation.MonsterZone);
            ClientCard card = f.Add(Void, CardLocation.SpellZone);
            SetPrivate(f.Executor, "_voidRevealedType", CardType.Trap);
            f.Chain(card, true);
            IList<ClientCard> selected = f.Select(HintMsg.AddToHand, 2, 2,
                Card(ElFusion, CardLocation.Deck), Card(Wendi, CardLocation.Deck),
                Card(Squamata, CardLocation.Deck), Card(Schism, CardLocation.Deck));
            Has(selected, ElFusion, "Void failed to choose the Spell type");
            Has(selected, Wendi, "Void failed to choose the WIND material");
        });

        Run("Armageddon Knight sends Squamata into the adaptive route", () =>
        {
            Fixture f = new Fixture();
            ClientCard armageddon = f.Add(Armageddon, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(armageddon, 0),
                "Armageddon Knight effect was rejected");
            f.Chain(armageddon, true);
            Is(f.Select(HintMsg.ToGrave, Card(Squamata, CardLocation.Deck),
                Card(Grysta, CardLocation.Deck), Card(Dragon, CardLocation.Deck)),
                Squamata, "Armageddon Knight missed the Squamata starter");
        });

        Run("Double Armageddon route bridges Mesh through Lev and Evil into Void", () =>
        {
            Fixture f = new Fixture();
            ClientCard spentArmageddon = f.Add(Armageddon, CardLocation.Removed);
            f.Add(Squamata, CardLocation.Removed);
            f.Add(Grysta, CardLocation.Removed);
            ClientCard discardArmageddon = f.Add(Armageddon, CardLocation.Hand);
            ClientCard mesh = f.Add(Mesh, CardLocation.MonsterZone);

            f.Chain(mesh, true);
            Is(f.Select(HintMsg.AddToHand, Card(Lev, CardLocation.Deck),
                Card(Schism, CardLocation.Deck), Card(ElFusion, CardLocation.Deck)), Lev,
                "Meshachrer did not search Lev for the recorded Armageddon route");
            ClientCard lev = f.Add(Lev, CardLocation.Hand);
            f.EndChain();

            Require(f.AI.OnSelectEffectYn(lev, Desc(Lev, 0)),
                "Lev activation was rejected after the Armageddon opening");
            f.Move(lev, CardLocation.SpellZone);
            f.Chain(lev, true);
            ClientCard evil = f.Extra(Evil);
            Is(f.Select(HintMsg.ToGrave, evil, f.Extra(Apkallone), f.Extra(Construct)), Evil,
                "Lev did not send Infernoid Evil for the Void bridge");
            f.Move(evil, CardLocation.Grave);
            f.EndChain();

            Require(f.AI.OnSelectEffectYn(evil, Desc(Evil, 0)),
                "Infernoid Evil did not activate from the Graveyard");
            f.Chain(evil, true);
            Is(f.Select(HintMsg.AddToHand, Card(Void, CardLocation.Deck),
                Card(Schism, CardLocation.Deck)), Void,
                "Infernoid Evil did not search Void Unleashing");
            f.Add(Void, CardLocation.Hand);
            f.EndChain();

            Require(f.AI.OnSelectEffectYn(lev, Desc(Lev, 1)),
                "Lev did not continue after Infernoid Evil found Void");
            f.Chain(lev, true);
            Is(f.Select(HintMsg.Release, mesh), Mesh,
                "Lev did not tribute the route's Meshachrer");
            f.Move(mesh, CardLocation.Grave);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Construct), f.Extra(Winda)), Construct,
                "Lev did not bridge the recorded route into Construct");

            Require(spentArmageddon.Location == CardLocation.Removed &&
                discardArmageddon.Location == CardLocation.Hand,
                "Armageddon route changed the recorded banished body or future Void cost");
        });

        Run("Squamata sends Dragon into visible backrow", () =>
        {
            Fixture f = new Fixture();
            f.Add(Schism, CardLocation.SpellZone, 1, true);
            ClientCard squamata = f.Add(Squamata, CardLocation.Grave);
            f.Chain(squamata, true);
            Is(f.Select(HintMsg.ToGrave, Card(Dragon, CardLocation.Deck),
                Card(Hedgehog, CardLocation.Deck), Card(Wendi, CardLocation.Deck)),
                Dragon, "Squamata failed to convert into backrow removal");
        });

        Run("Squamata sends Grysta when a legal fusion continuation exists", () =>
        {
            Fixture f = new Fixture();
            f.Add(Wendi, CardLocation.Hand);
            f.Add(MaxxC, CardLocation.Hand);
            ClientCard squamata = f.Add(Squamata, CardLocation.Grave);
            f.Chain(squamata, true);
            Is(f.Select(HintMsg.ToGrave, Card(Grysta, CardLocation.Deck),
                Card(Hedgehog, CardLocation.Deck), Card(Beast, CardLocation.Deck)),
                Grysta, "Squamata missed the adaptive fusion extender");
        });

        Run("Schism chooses Winda for the opponent-turn floodgate", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone);
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, Card(Winda, CardLocation.Extra),
                Card(Construct, CardLocation.Extra)), Winda,
                "Schism failed to establish Winda's summon limit");
        });

        Run("Schism uses Construct to remove a live Hope Harbinger", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(HopeHarbinger, CardLocation.MonsterZone, 1);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone);
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, Card(Winda, CardLocation.Extra),
                Card(Apkallone, CardLocation.Extra), Card(Construct, CardLocation.Extra)), Construct,
                "Schism left Hope Harbinger live instead of using its LIGHT send");
        });

        Run("Schism uses Apkallone when Hope Harbinger has no matching Fusion answer", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(HopeHarbinger, CardLocation.MonsterZone, 1);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone);
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, Card(Winda, CardLocation.Extra),
                Card(Apkallone, CardLocation.Extra)), Apkallone,
                "Schism made Winda while Hope Harbinger remained able to negate the follow-up");
        });

        Run("Schism uses Apkallone to disable a visible recursive control engine", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(EternalSoul, CardLocation.SpellZone, 1);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone);
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, Card(Winda, CardLocation.Extra),
                Card(Apkallone, CardLocation.Extra), Card(Construct, CardLocation.Extra)), Apkallone,
                "Schism made Winda while Eternal Soul remained live");
        });

        Run("Quick Fusion uses Apkallone against an established Extra Deck negate", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(CyberDragonInfinity, CardLocation.MonsterZone, 1);
            ClientCard fusion = f.Add(ElFusion, CardLocation.SpellZone);
            f.Chain(fusion, true);
            Is(f.Select(HintMsg.SpSummon, Card(Winda, CardLocation.Extra),
                Card(Apkallone, CardLocation.Extra)), Apkallone,
                "Quick Fusion left Cyber Dragon Infinity live behind Winda");

            Fixture effectText = new Fixture();
            effectText.Duel.Player = 1;
            effectText.Add(TirasKeeperOfGenesis, CardLocation.MonsterZone, 1);
            ClientCard secondFusion = effectText.Add(ElFusion, CardLocation.SpellZone);
            effectText.Chain(secondFusion, true);
            Is(effectText.Select(HintMsg.SpSummon, Card(Winda, CardLocation.Extra),
                Card(Apkallone, CardLocation.Extra)), Apkallone,
                "Quick Fusion ignored Tiras's removal and protection capabilities");
        });

        Run("Schism sends only a monster matching Winda's DARK attribute", () =>
        {
            Fixture light = new Fixture();
            light.Chain(light.Add(Schism, CardLocation.SpellZone), true);
            light.Select(HintMsg.SpSummon, light.Extra(Winda));
            light.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(!light.AI.OnSelectYesNo(Desc(Schism, 0)),
                "Schism tried to send a LIGHT monster after summoning DARK Winda");

            Fixture dark = new Fixture();
            dark.Chain(dark.Add(Schism, CardLocation.SpellZone), true);
            dark.Select(HintMsg.SpSummon, dark.Extra(Winda));
            dark.Add(DarkMagician, CardLocation.MonsterZone, 1);
            Require(dark.AI.OnSelectYesNo(Desc(Schism, 0)),
                "Schism declined its legal DARK send after summoning Winda");
        });

        Run("Schism keeps the last useful Flip when it is Winda's only DARK material", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone);
            f.Add(Squamata, CardLocation.MonsterZone, 0, true);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            Require(!f.AI.OnSelectEffectYn(schism, 0),
                "Schism banished Wendikuruhu's last Flip without an immediate threat");
        });

        Run("Prepared Flip shell establishes Winda before the first Special Summon", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone);
            ClientCard flip = f.Add(Squamata, CardLocation.MonsterZone, 0, true);
            ClientCard dark = f.Add(Hedgehog, CardLocation.Grave);
            ClientCard wendi = f.Add(Wendi, CardLocation.Grave);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            Require(f.AI.OnSelectEffectYn(schism, 0),
                "Protected Schism waited until Winda could no longer count the first summon");
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Apkallone), f.Extra(Winda)), Winda,
                "Protected pre-summon Schism failed to establish the summon limit");
            IList<ClientCard> materials = f.Select(HintMsg.FusionMaterial, 2, 2, flip, dark, wendi);
            Require(materials.Contains(dark) && materials.Contains(wendi),
                "Schism spent the last Flip despite a complete graveyard pair");
        });

        Run("Interrupted shell still establishes Winda before the first Special Summon", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Squamata, CardLocation.Grave);
            f.Add(Wendi, CardLocation.Grave);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            Require(f.AI.OnSelectEffectYn(schism, 0),
                "Schism waited despite legal Winda materials");
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda), f.Extra(Apkallone),
                f.Extra(Construct)), Winda,
                "Interrupted shell did not prioritize the pre-summon Winda lock");
        });

        Run("Generic reposition preserves Wendikuruhu's final Flip fuel", () =>
        {
            Fixture f = new Fixture();
            f.Add(Winda, CardLocation.MonsterZone);
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            ClientCard squamata = f.Add(Squamata, CardLocation.MonsterZone, 0, true);
            squamata.ActionIndex[(int)MainPhaseAction.MainAction.Repos] = 0;
            MainPhase main = new MainPhase { CanEndPhase = true };
            main.ReposableCards.Add(squamata);
            f.Duel.MainPhase = main;
            MainPhaseAction action = f.AI.OnSelectIdleCmd(main);
            Require(action.Action != MainPhaseAction.MainAction.Repos,
                "Generic reposition exposed the only Flip body needed by Wendikuruhu");
        });

        Run("Late Schism removes Blue-Eyes Alternative instead of making Winda", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone);
            f.Add(Veiler, CardLocation.Grave);
            f.Add(Squamata, CardLocation.MonsterZone);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            ClientCard threat = f.Add(BlueEyesAlternative, CardLocation.MonsterZone, 1);
            ClientCard fusion = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
            f.Duel.LastSummonPlayer = 1;
            f.Executor.OnSpSummoned();
            f.Chain(threat, false);
            Require(f.AI.OnSelectEffectYn(schism, 0),
                "Schism did not stop Alternative from becoming Xyz material");
            Require(!f.AI.OnSelectEffectYn(fusion, 0),
                "El Fusion tried to negate Alternative while Schism could remove the material");
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda), f.Extra(Apkallone),
                f.Extra(Construct), f.Extra(Shekhinaga)), Construct,
                "Late Winda allowed a second summon instead of removing Alternative");
        });

        Run("Late Schism removes a Rank V extender by Attribute", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone);
            f.Add(Veiler, CardLocation.Grave);
            f.Add(Squamata, CardLocation.MonsterZone);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            ClientCard fusion = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
            ClientCard extender = f.Add(CyberDragon, CardLocation.MonsterZone, 1);
            f.Duel.LastSummonPlayer = 1;
            f.Executor.OnSpSummoned();
            f.Chain(extender, false);
            Require(f.AI.OnSelectEffectYn(schism, 0),
                "Schism let the first Rank V material remain available");
            Require(!f.AI.OnSelectEffectYn(fusion, 0),
                "El Fusion spent the route-denial window on one Rank V material");
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda), f.Extra(Apkallone),
                f.Extra(Construct)), Construct,
                "Late Winda left the LIGHT Rank V material on the field");
        });

        Run("Late Schism uses Winda when it can also send the DARK material", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone);
            f.Add(Squamata, CardLocation.MonsterZone);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            ClientCard material = f.Add(DarkMagician, CardLocation.MonsterZone, 1);
            f.Duel.LastSummonPlayer = 1;
            f.Executor.OnSpSummoned();
            f.Chain(material, false);
            Require(f.AI.OnSelectEffectYn(schism, 0),
                "Schism ignored a removable DARK summon material");
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda), f.Extra(Apkallone),
                f.Extra(Construct)), Winda,
                "Schism missed the Winda line that also sends the DARK material");
        });

        Run("Prepared control board ignores a resolving one-shot draw Spell", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone);
            f.Add(Squamata, CardLocation.MonsterZone);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            ClientCard fusion = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
            ClientCard tradeIn = f.Add(TradeIn, CardLocation.SpellZone, 1);
            f.Chain(tradeIn, false);
            Require(!f.AI.OnSelectEffectYn(schism, 0),
                "Schism spent the Winda branch on a resolving Trade-In");
            Require(!f.AI.OnSelectEffectYn(fusion, 0),
                "El Shaddoll Fusion tried to make Apkallone after Trade-In had already resolved");
        });

        Run("Prepared control board answers persistent Circle with El Fusion first", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone);
            f.Add(Squamata, CardLocation.MonsterZone);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            ClientCard fusion = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
            ClientCard circle = f.Add(DarkMagicalCircle, CardLocation.SpellZone, 1);
            f.Chain(circle, false);
            Require(!f.AI.OnSelectEffectYn(schism, 0),
                "Schism consumed the Winda branch before El Fusion could answer Circle");
            Require(f.AI.OnSelectEffectYn(fusion, 0),
                "El Shaddoll Fusion ignored an established Dark Magical Circle");
            f.Chain(fusion, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda), f.Extra(Apkallone)), Apkallone,
                "El Shaddoll Fusion made Winda while Dark Magical Circle remained live");
        });

        Run("El Fusion without Schism makes Winda after an opposing Special Summon", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Squamata, CardLocation.Hand);
            f.Add(Armageddon, CardLocation.Hand);
            ClientCard fusion = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Duel.LastSummonPlayer = 1;
            f.Executor.OnSpSummoned();
            Require(f.AI.OnSelectEffectYn(fusion, 0),
                "El Shaddoll Fusion missed the Winda fallback when Schism was unavailable");
            f.Chain(fusion, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda)), Winda,
                "El Shaddoll Fusion used Apkallone on a vanilla body instead of establishing Winda");
        });

        Run("Schism keeps the response window when Maxx C makes El Fusion unavailable", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone);
            f.Add(Squamata, CardLocation.MonsterZone);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            ClientCard fusion = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
            ClientCard threat = f.Add(BlueEyesAlternative, CardLocation.MonsterZone, 1);
            IList<int> resolved = (IList<int>)typeof(DefaultExecutor)
                .GetField("enemyResolvedEffectIdList", Flags).GetValue(f.Executor);
            resolved.Add(MaxxC);
            f.Duel.LastSummonPlayer = 1;
            f.Executor.OnSpSummoned();
            f.Chain(threat, false);
            Require(f.AI.OnSelectEffectYn(schism, 0),
                "Schism yielded to an El Fusion branch that could not activate");
            Require(!f.AI.OnSelectEffectYn(fusion, 0),
                "El Fusion ignored the resolved Maxx C stop condition");
        });

        Run("Squamata sent by El Fusion sends Tohushaddoll Grysta", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone);
            ClientCard squamata = f.Add(Squamata, CardLocation.Grave);
            f.Add(Apkallone, CardLocation.MonsterZone);
            f.Add(Schism, CardLocation.SpellZone, 0, true);
            f.Chain(squamata, true);
            Is(f.Select(HintMsg.ToGrave, Card(Grysta, CardLocation.Deck),
                Card(Hedgehog, CardLocation.Deck), Card(Wendi, CardLocation.Deck)), Grysta,
                "Squamata did not send Tohushaddoll Grysta for the follow-up Fusion");
        });

        Run("Tohushaddoll Grysta converts the branch into live Shekhinaga", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone);
            f.Add(Squamata, CardLocation.MonsterZone);
            f.Add(Schism, CardLocation.SpellZone, 0, true);
            f.Add(BlueEyesAlternative, CardLocation.MonsterZone, 1);
            ClientCard elFusion = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
            f.Chain(elFusion, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Apkallone), f.Extra(Winda)), Apkallone,
                "Prepared branch did not establish Apkallone state");
            f.EndChain();

            f.Add(Resh, CardLocation.Hand);
            ClientCard earthMaterial = f.Add(MaxxC, CardLocation.Hand);
            ClientCard tohushaddoll = f.Add(Grysta, CardLocation.Grave);
            f.Chain(tohushaddoll, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Construct), f.Extra(Shekhinaga),
                f.Extra(Winda)), Shekhinaga,
                "Tohushaddoll Grysta did not choose live Shekhinaga with a Shaddoll cost");
            IList<ClientCard> materials = f.Select(HintMsg.FusionMaterial, 2, 2,
                earthMaterial, tohushaddoll,
                f.Bot.GetMonsters().First(c => c.IsCode(Wendikuruhu)));
            Has(materials, MaxxC, "Shekhinaga branch did not use the available EARTH material");
            Has(materials, Grysta, "Shekhinaga branch did not use Tohushaddoll Grysta");
        });

        Run("Going second fusion chooses Construct over premature Winda", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 2;
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            ClientCard fusion = f.Add(Fusion, CardLocation.SpellZone);
            f.Chain(fusion, true);
            Is(f.Select(HintMsg.SpSummon, Card(Winda, CardLocation.Extra),
                Card(Construct, CardLocation.Extra)), Construct,
                "Board breaking was blocked by an early Winda choice");
        });

        Run("Fusion material gains value from Squamata and preserves Veiler", () =>
        {
            Fixture f = new Fixture();
            ClientCard fusion = f.Add(Fusion, CardLocation.SpellZone);
            f.Chain(fusion, true);
            IList<ClientCard> selected = f.Select(HintMsg.FusionMaterial, 1, 2,
                Card(Squamata, CardLocation.Hand), Card(Veiler, CardLocation.Hand));
            Is(selected[0], Squamata,
                "Material policy spent live interaction before a Shaddoll trigger");
            Require(selected.Count == 1, "Material policy consumed more cards than the prompt required");
        });

        Run("Wendikuruhu flips the useful own Flip monster first", () =>
        {
            Fixture f = new Fixture();
            ClientCard wendik = f.Add(Wendikuruhu, CardLocation.MonsterZone);
            ClientCard own = Card(Squamata, CardLocation.MonsterZone, true);
            own.Controller = 0;
            ClientCard enemy = Card(BlueEyes, CardLocation.MonsterZone, true);
            enemy.Controller = 1;
            f.Chain(wendik, true);
            IList<ClientCard> selected = f.Select(HintMsg.PosChange, 1, 2, own, enemy);
            Is(selected[0], Squamata,
                "Flip-control selected the opponent's facedown monster first");
            Require(selected.Count == 1, "Flip-control exposed more facedown cards than necessary");
        });

        Run("Wendikuruhu turns the opponent's best face-up monster down", () =>
        {
            Fixture f = new Fixture();
            ClientCard wendik = f.Add(Wendikuruhu, CardLocation.MonsterZone);
            ClientCard own = Card(Wendi, CardLocation.MonsterZone);
            own.Controller = 0;
            ClientCard enemy = Card(BlueEyes, CardLocation.MonsterZone);
            enemy.Controller = 1;
            f.Chain(wendik, true);
            Is(f.Select(HintMsg.PosChange, own, enemy), BlueEyes,
                "Flip-control failed to select the opposing threat");
        });

        Run("Recorded Lev board keeps live Wendikuruhu Flip fuel", () =>
        {
            Fixture f = ExecuteLevOpening();
            f.Duel.Turn = 2;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            ClientCard wendik = f.Bot.GetMonsters()
                .First(c => c.IsCode(Wendikuruhu));
            ClientCard squamata = f.Bot.GetMonsters()
                .First(c => c.IsCode(Squamata));
            f.Add(BlueEyesAlternative, CardLocation.MonsterZone, 1);
            Require(squamata.IsFacedown(),
                "Recorded board exposed the Flip fuel before the opponent's turn");
            Require(f.AI.OnSelectEffectYn(wendik, Desc(Wendikuruhu, 0)),
                "Recorded board claimed Wendikuruhu interaction without a legal activation");
            f.Chain(wendik, true);
            Is(f.Select(HintMsg.PosChange, squamata), Squamata,
                "Wendikuruhu did not flip the prepared Squamata");
            Require(f.AI.OnSelectYesNo(Desc(Wendikuruhu, 2)),
                "Wendikuruhu declined to turn the opposing monster face-down");
        });

        Run("Winda shell preserves Wendikuruhu until an opposing monster appears", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 2;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            f.Add(Winda, CardLocation.MonsterZone);
            ClientCard wendik = f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Squamata, CardLocation.MonsterZone, 0, true);

            Require(!f.AI.OnSelectEffectYn(wendik, Desc(Wendikuruhu, 0)),
                "Wendikuruhu exposed its Flip fuel before the opponent committed a monster");

            f.Add(BlueEyesAlternative, CardLocation.MonsterZone, 1);
            Require(f.AI.OnSelectEffectYn(wendik, Desc(Wendikuruhu, 0)),
                "Wendikuruhu missed Alternative White Dragon after preserving the Flip fuel");
        });

        Run("Ariel prioritizes the opponent's Extra Deck grave resource", () =>
        {
            Fixture f = new Fixture();
            ClientCard ariel = f.Add(Ariel, CardLocation.Grave);
            ClientCard own = Card(Squamata, CardLocation.Grave);
            own.Controller = 0;
            ClientCard enemy = Card(Construct, CardLocation.Grave); enemy.Controller = 1;
            ClientCard secondEnemy = Card(Winda, CardLocation.Grave); secondEnemy.Controller = 1;
            f.Chain(ariel, true);
            IList<ClientCard> selected = f.Select(HintMsg.Remove, 1, 3, own, enemy, secondEnemy);
            Is(selected[0], Construct,
                "Ariel banished an own resource before the opponent's Fusion");
            Require(selected.Count == 2 && selected.All(c => c.Controller == 1),
                "Ariel failed to banish all useful enemy targets or consumed an own resource");
        });

        Run("Ariel banishes live Orcust recursion before a generic Extra Deck body", () =>
        {
            Fixture f = new Fixture();
            ClientCard ariel = f.Add(Ariel, CardLocation.Grave);
            ClientCard cymbal = Card(OrcustCymbalSkeleton, CardLocation.Grave); cymbal.Controller = 1;
            ClientCard fusion = Card(Construct, CardLocation.Grave); fusion.Controller = 1;
            f.Chain(ariel, true);
            Is(f.Select(HintMsg.Remove, cymbal, fusion), OrcustCymbalSkeleton,
                "Ariel left Orcust Cymbal Skeleton live to revive the Orcust board");
        });

        Run("Ariel recognizes Return of the Dragon Lords as live grave protection", () =>
        {
            Fixture f = new Fixture();
            ClientCard ariel = f.Add(Ariel, CardLocation.Grave);
            ClientCard protection = f.Add(ReturnDragonLords, CardLocation.Grave, 1);
            ClientCard dragon = f.Add(BlueEyes, CardLocation.Grave, 1);
            Require(f.AI.OnSelectEffectYn(ariel, 0),
                "Ariel ignored live Dragon destruction protection in the opponent's GY");
            f.Chain(ariel, true);
            Is(f.Select(HintMsg.Remove, protection, dragon), ReturnDragonLords,
                "Ariel banished a vanilla Dragon before its live grave protection");
        });

        Run("Ariel removes Magician Navigation before a generic grave monster", () =>
        {
            Fixture f = new Fixture();
            ClientCard ariel = f.Add(Ariel, CardLocation.Grave);
            ClientCard navigation = f.Add(MagicianNavigation, CardLocation.Grave, 1);
            ClientCard monster = f.Add(BlueEyes, CardLocation.Grave, 1);
            f.Chain(ariel, true);
            Is(f.Select(HintMsg.Remove, navigation, monster), MagicianNavigation,
                "Ariel left Navigation's grave negate available");
        });

        Run("Lev control Ariel revives Squamata instead of the largest banished body", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            ClientCard wendikuruhu = f.Add(Wendikuruhu, CardLocation.MonsterZone);
            ClientCard elFusion = f.Add(ElFusion, CardLocation.SpellZone);
            f.Chain(elFusion, true);
            f.Executor.OnMove(wendikuruhu, 0, (int)CardLocation.Extra,
                0, (int)CardLocation.MonsterZone);
            ClientCard ariel = f.Add(Ariel, CardLocation.MonsterZone);
            ClientCard squamata = f.Add(Squamata, CardLocation.Removed);
            ClientCard tohushaddoll = f.Add(Grysta, CardLocation.Removed);
            f.Chain(ariel, true);
            Is(f.Select(HintMsg.SpSummon, tohushaddoll, squamata), Squamata,
                "Ariel revived the larger body instead of control-piece Squamata");
        });

        Run("Resolved Maxx C shortens extension after a functional board", () =>
        {
            Fixture f = new Fixture();
            f.Add(Winda, CardLocation.MonsterZone);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(MaxxC, CardLocation.Hand);
            ClientCard fusion = f.Add(Fusion, CardLocation.Hand);
            IList<int> resolved = (IList<int>)typeof(DefaultExecutor)
                .GetField("enemyResolvedEffectIdList", Flags).GetValue(f.Executor);
            resolved.Add(MaxxC);
            Require(!f.AI.OnSelectEffectYn(fusion, 0),
                "The executor extended into Maxx C despite already having Winda");
        });

        Run("Droll activates only in the opponent's legal post-search turn", () =>
        {
            Fixture f = new Fixture();
            ClientCard droll = f.Add(Droll, CardLocation.Hand);
            f.Duel.Player = 1;
            Require(f.AI.OnSelectEffectYn(droll, 0), "Droll declined the opponent's search window");
            Fixture ownTurn = new Fixture();
            ClientCard ownDroll = ownTurn.Add(Droll, CardLocation.Hand);
            ownTurn.Duel.Player = 0;
            Require(!ownTurn.AI.OnSelectEffectYn(ownDroll, 0),
                "Droll was spent during our own turn");
        });

        Run("Schism waits instead of fusing into an empty opponent board", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendi, CardLocation.Grave);
            f.Add(MaxxC, CardLocation.Grave);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            Require(!f.AI.OnSelectEffectYn(schism, 0),
                "Schism spent its once-per-turn interaction without a threat");
        });

        Run("Schism holds when distinct materials cannot make a control Fusion", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendi, CardLocation.Grave);
            f.Add(MaxxC, CardLocation.Grave);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            Require(!f.AI.OnSelectEffectYn(schism, 0),
                "WIND and EARTH materials cannot make Winda or Apkallone");
        });

        Run("Schism makes Winda after the opponent commits a Special Summon", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendi, CardLocation.Grave);
            f.Add(Squamata, CardLocation.Grave);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            f.Duel.LastSummonPlayer = 1;
            f.Executor.OnSpSummoned();
            Require(f.AI.OnSelectEffectYn(schism, 0),
                "Schism missed the lock window after the opponent's first Special Summon");
        });

        Run("Schism responds before a visible continuous control engine snowballs", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendi, CardLocation.Grave);
            f.Add(Squamata, CardLocation.Grave);
            f.Add(DarkMagicalCircle, CardLocation.SpellZone, 1);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            Require(f.AI.OnSelectEffectYn(schism, 0),
                "Schism waited while Dark Magical Circle was already live");
        });

        Run("Construct sends Dragon to break a visible recursive backrow", () =>
        {
            Fixture f = new Fixture();
            f.Add(EternalSoul, CardLocation.SpellZone, 1);
            ClientCard construct = f.Add(Construct, CardLocation.MonsterZone);
            f.Chain(construct, true);
            Is(f.Select(HintMsg.ToGrave, Card(Dragon, CardLocation.Deck),
                Card(Squamata, CardLocation.Deck)), Dragon,
                "Construct sent generic engine while Eternal Soul remained live");
        });

        Run("Schism does not count hand monsters as Fusion material", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendi, CardLocation.Hand);
            f.Add(MaxxC, CardLocation.Grave);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            f.Duel.LastSummonPlayer = 1;
            f.Executor.OnSpSummoned();
            Require(!f.AI.OnSelectEffectYn(schism, 0),
                "Schism treated an illegal hand monster as Fusion material");
        });

        Run("Schism responds when backrow removal threatens it", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendi, CardLocation.Grave);
            f.Add(Squamata, CardLocation.Grave);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
            ClientCard duster = f.Add(18144506, CardLocation.SpellZone, 1);
            f.Chain(duster, false);
            Require(f.AI.OnSelectEffectYn(schism, 0),
                "Schism allowed mass backrow removal to erase it without a response");
        });

        Run("Meshachrer search prefers Void Unleashing as the broad extender", () =>
        {
            Fixture f = new Fixture();
            f.Add(Grysta, CardLocation.Hand);
            f.Add(Lev, CardLocation.SpellZone);
            ClientCard mesh = f.Add(Mesh, CardLocation.MonsterZone);
            f.Chain(mesh, true);
            Is(f.Select(HintMsg.AddToHand, Card(Void, CardLocation.Deck),
                Card(Fusion, CardLocation.Deck), Card(Schism, CardLocation.Deck)),
                Void, "Meshachrer did not select the highest-coverage starter");
        });

        Run("Apkallone search prepares Schism before a redundant monster", () =>
        {
            Fixture f = new Fixture();
            ClientCard apkallone = f.Add(Apkallone, CardLocation.Grave);
            f.Chain(apkallone, true);
            Is(f.Select(HintMsg.AddToHand, Card(Schism, CardLocation.Deck),
                Card(Squamata, CardLocation.Deck)), Schism,
                "Apkallone failed to preserve opponent-turn interaction");
        });

        Run("Dragon forgets a confirmed set card after its public identity is cleared", () =>
        {
            foreach (bool shuffled in new[] { false, true })
            {
                Fixture f = new Fixture();
                ClientCard known = f.Add(ElFusion, CardLocation.SpellZone, 1, true);
                ClientCard unknown = f.Add(ElFusion, CardLocation.SpellZone, 1, true);
                unknown.SetId(0);
                f.EndChain();
                // Mirror GameBehavior.OnShuffleSetCard clearing the public ID.
                if (shuffled) known.SetId(0);
                ClientCard dragon = f.Add(Dragon, CardLocation.Grave);
                Require(f.AI.OnSelectEffectYn(dragon, Desc(Dragon, 1)),
                    "Dragon declined an offered opposing Spell/Trap target");
                f.Chain(dragon, false);
                ClientCard target = f.Select(HintMsg.Destroy, known, unknown);
                Require(target == (shuffled ? known : unknown),
                    "Dragon ignored a public reveal or used it after the shuffle");
            }
        });

        Run("Apkallone declines its optional negate without an enemy target", () =>
        {
            Fixture f = new Fixture();
            ClientCard apkallone = f.Add(Apkallone, CardLocation.MonsterZone);
            f.Add(Wendi, CardLocation.MonsterZone);
            Require(!f.AI.OnSelectEffectYn(apkallone, Desc(Apkallone, 0)),
                "Apkallone activated only to negate a friendly card");
        });

        Run("Apkallone holds its negate against a lone Normal Monster", () =>
        {
            Fixture f = new Fixture();
            ClientCard apkallone = f.Add(Apkallone, CardLocation.MonsterZone);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(!f.AI.OnSelectEffectYn(apkallone, Desc(Apkallone, 0)),
                "Apkallone spent its optional negate without an opposing effect");
        });

        Run("Apkallone targets the live enemy card instead of itself", () =>
        {
            Fixture f = new Fixture();
            ClientCard apkallone = f.Add(Apkallone, CardLocation.MonsterZone);
            ClientCard enemy = f.Add(HopeHarbinger, CardLocation.MonsterZone, 1);
            Require(f.AI.OnSelectEffectYn(apkallone, Desc(Apkallone, 0)),
                "Apkallone declined a useful enemy negate");
            f.Chain(apkallone, false);
            Is(f.Select(HintMsg.Disable, apkallone, enemy), HopeHarbinger,
                "Apkallone selected a friendly negate target");
        });

        Run("Apkallone negates recursive engines before a vanilla attacker", () =>
        {
            Fixture f = new Fixture();
            ClientCard apkallone = f.Add(Apkallone, CardLocation.MonsterZone);
            ClientCard blueEyes = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            ClientCard eternalSoul = f.Add(48680970, CardLocation.SpellZone, 1);
            ClientCard circle = f.Add(47222536, CardLocation.SpellZone, 1);
            f.Chain(apkallone, true);
            Is(f.Select(HintMsg.Disable, blueEyes, circle, eternalSoul), 48680970,
                "Apkallone ignored Eternal Soul's recursive engine value");
        });

        Run("Apkallone prioritizes a live negate over raw attack points", () =>
        {
            Fixture f = new Fixture();
            ClientCard apkallone = f.Add(Apkallone, CardLocation.MonsterZone);
            ClientCard blueEyes = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            ClientCard harbinger = f.Add(63767246, CardLocation.MonsterZone, 1);
            f.Chain(apkallone, true);
            Is(f.Select(HintMsg.Disable, blueEyes, harbinger), 63767246,
                "Apkallone negated the vanilla body instead of Hope Harbinger");
        });

        Run("A continuously negated Apkallone does not predict a useful resolution", () =>
        {
            Fixture f = new Fixture();
            ClientCard apkallone = f.Add(Apkallone, CardLocation.MonsterZone);
            Set(apkallone, "Disabled", 1);
            f.Add(HopeHarbinger, CardLocation.MonsterZone, 1);
            Require(!f.AI.OnSelectEffectYn(apkallone, Desc(Apkallone, 0)),
                "A disabled Apkallone attempted to use its optional negate");
        });

        Run("Low-ATK utility monster chooses Defense to avoid lethal exposure", () =>
        {
            Fixture f = new Fixture();
            f.Bot.LifePoints = 1000;
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            CardPosition selected = f.Executor.OnSelectPosition(Purulia,
                new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence });
            Require(selected == CardPosition.FaceUpDefence,
                "A 100 ATK utility monster was exposed in Attack Position");
        });

        Run("Resh revives Winda to rebuild the control plan", () =>
        {
            Fixture f = new Fixture();
            ClientCard resh = f.Add(Resh, CardLocation.SpellZone);
            ClientCard winda = f.Add(Winda, CardLocation.Grave);
            Require(f.AI.OnSelectEffectYn(resh, Desc(Resh, 0)),
                "Resh declined a live Winda rebuild");
            f.Chain(resh, true);
            Is(f.Select(HintMsg.SpSummon, winda, Card(Squamata, CardLocation.Grave)),
                Winda, "Resh revived a low-value body instead of Winda");
        });

        Run("Resh flips a prepared Shaddoll without exposing another monster", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            ClientCard resh = f.Add(Resh, CardLocation.Grave);
            ClientCard squamata = f.Add(Squamata, CardLocation.MonsterZone, 0, true);
            f.Add(Wendi, CardLocation.Grave);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(f.AI.OnSelectEffectYn(resh, Desc(Resh, 1)),
                "Resh declined a useful opponent-turn Flip interaction");
            f.Chain(resh, true);
            Is(f.Select(HintMsg.PosChange, squamata), Squamata,
                "Resh did not flip the prepared control monster");
        });

        Run("Fusion material preserves an established Winda", () =>
        {
            Fixture f = new Fixture();
            ClientCard fusion = f.Add(Fusion, CardLocation.SpellZone);
            ClientCard winda = f.Add(Winda, CardLocation.MonsterZone);
            ClientCard squamata = f.Add(Squamata, CardLocation.MonsterZone);
            f.Chain(fusion, true);
            Is(f.Select(HintMsg.FusionMaterial, 1, 1, winda, squamata)[0], Squamata,
                "Fusion planning consumed the active floodgate without justification");
        });

        Run("Active Winda stops redundant Fusion extension", () =>
        {
            Fixture f = new Fixture();
            f.Add(Winda, CardLocation.MonsterZone);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(Veiler, CardLocation.Hand);
            ClientCard fusion = f.Add(Fusion, CardLocation.Hand);
            Require(!f.AI.OnSelectEffectYn(fusion, 0),
                "The executor weakened its Winda lock with another Fusion");
        });

        Run("A safe lethal board stops extending and proceeds toward battle", () =>
        {
            Fixture f = new Fixture();
            f.Enemy.LifePoints = 2000;
            f.Add(Construct, CardLocation.MonsterZone);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(Veiler, CardLocation.Hand);
            ClientCard fusion = f.Add(Fusion, CardLocation.Hand);
            Require(!f.AI.OnSelectEffectYn(fusion, 0),
                "The executor extended instead of preserving on-board lethal damage");
        });

        Run("Unknown backrow prevents the safe-lethal shortcut", () =>
        {
            Fixture f = new Fixture();
            f.Enemy.LifePoints = 2000;
            f.Add(Construct, CardLocation.MonsterZone);
            f.Add(Schism, CardLocation.SpellZone, 1, true);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(Veiler, CardLocation.Hand);
            ClientCard fusion = f.Add(Fusion, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(fusion, 0),
                "The executor treated unknown backrow as guaranteed safe lethal");
        });

        Run("Scheiren sends a live Shaddoll from hand before milling", () =>
        {
            Fixture f = new Fixture();
            ClientCard scheiren = f.Add(Scheiren, CardLocation.Hand);
            ClientCard beast = f.Add(Beast, CardLocation.Hand);
            f.Add(Armageddon, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(scheiren, Desc(Scheiren, 0)),
                "Scheiren rejected a live Shaddoll send and mill line");
            f.Chain(scheiren, true);
            Is(f.Select(HintMsg.ToGrave, beast, Card(Armageddon, CardLocation.Hand)), Beast,
                "Scheiren sent a generic monster instead of the valuable Shaddoll trigger");

            Fixture noShaddoll = new Fixture();
            ClientCard strandedScheiren = noShaddoll.Add(Scheiren, CardLocation.Hand);
            noShaddoll.Add(Armageddon, CardLocation.Hand);
            Require(!noShaddoll.AI.OnSelectEffectYn(strandedScheiren, Desc(Scheiren, 0)),
                "Scheiren spent a non-Shaddoll hand card without an engine payoff");
        });

        Run("Cartesia selects Granguignol and preserves its hand interaction", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            ClientCard cartesia = f.Add(Cartesia, CardLocation.MonsterZone);
            ClientCard beast = f.Add(Beast, CardLocation.Hand);
            ClientCard ash = f.Add(Ash, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(cartesia, Desc(Cartesia, 1)),
                "Cartesia rejected a legal opponent-turn Fusion");
            f.Chain(cartesia, true);
            Is(f.Select(HintMsg.SpSummon, Card(Granguignol, CardLocation.Extra),
                Card(Construct, CardLocation.Extra)), Granguignol,
                "Cartesia missed the deck's dedicated named Fusion");
            IList<ClientCard> materials = f.Select(HintMsg.FusionMaterial, 2, 2,
                cartesia, beast, ash);
            Has(materials, Cartesia, "Cartesia did not include itself for Granguignol");
            Has(materials, Beast, "Cartesia missed the Shaddoll GY value in hand");
            Require(!materials.Any(c => c.IsCode(Ash)),
                "Cartesia consumed live hand interaction instead of the Shaddoll material");
        });

        Run("Faimena defends an exposed field at the end of the opponent's Main Phase 1", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 3;
            f.Duel.Player = 1;
            ClientCard faimena = f.Add(Faimena, CardLocation.Hand);
            ClientCard dragon = f.Add(Dragon, CardLocation.Hand);
            ClientCard cartesia = f.Add(Cartesia, CardLocation.Hand);
            const int mainEnd = 0x4;
            Func<int, int> offer = timing => f.AI.OnSelectChain(new[] { faimena },
                new[] { Desc(Faimena, 0) }, new[] { false }, timing);
            Require(offer(mainEnd) == -1, "Faimena defended against an empty field");
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(offer(0) == -1, "Faimena spent its last defensive play too early");
            f.Duel.Phase = DuelPhase.Main2;
            Require(offer(mainEnd) == -1, "Main Phase 2 was mistaken for a pending battle");
            f.Duel.Phase = DuelPhase.Main1;
            Require(offer(mainEnd) == 0, "Faimena missed the last window to summon a defender");
            f.Move(faimena, CardLocation.Grave);
            f.Chain(faimena, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Granguignol)), Granguignol,
                "Faimena missed the offered Dragon Fusion");
            IList<ClientCard> selected = f.Select(HintMsg.FusionMaterial, 2, 2, cartesia, dragon);
            Require(selected.Contains(cartesia) && selected.Contains(dragon),
                "Faimena failed to use Cartesia and the DARK material");
        });

        Run("Faimena preserves its discard for a real opponent-turn summon lock", () =>
        {
            Fixture f = new Fixture();
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            ClientCard faimena = f.Add(Faimena, CardLocation.Hand);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(Squamata, CardLocation.Hand);
            Require(!f.AI.OnSelectEffectYn(faimena, Desc(Faimena, 0)),
                "Faimena duplicated an ordinary Fusion effect on our own turn");

            Fixture turnZero = new Fixture();
            turnZero.Duel.Player = 1;
            turnZero.Add(BlueEyes, CardLocation.MonsterZone, 1);
            ClientCard quickFaimena = turnZero.Add(Faimena, CardLocation.Hand);
            ClientCard wendi = turnZero.Add(Wendi, CardLocation.Hand);
            ClientCard squamata = turnZero.Add(Squamata, CardLocation.Hand);
            Require(turnZero.AI.OnSelectEffectYn(quickFaimena, Desc(Faimena, 0)),
                "Faimena rejected a legal turn-zero Quick Fusion");
            turnZero.Move(quickFaimena, CardLocation.Grave);
            turnZero.Chain(quickFaimena, true);
            // Faimena can offer Dragon and Spellcaster Fusions. Construct is a Fairy.
            Is(turnZero.Select(HintMsg.SpSummon, turnZero.Extra(Apkallone),
                turnZero.Extra(Winda)), Winda,
                "Faimena chose Apkallone without a useful negate over Winda's summon lock");
            IList<ClientCard> materials = turnZero.Select(HintMsg.FusionMaterial, 2, 2,
                wendi, squamata);
            Has(materials, Wendi, "Faimena missed the non-DARK Shaddoll material");
            Has(materials, Squamata, "Faimena missed the DARK Shaddoll material");

            Fixture holdForTurnZero = new Fixture();
            ClientCard heldFaimena = holdForTurnZero.Add(Faimena, CardLocation.Hand);
            holdForTurnZero.Add(Wendi, CardLocation.Hand);
            holdForTurnZero.Add(Squamata, CardLocation.Hand);
            Require(!holdForTurnZero.AI.OnSelectEffectYn(heldFaimena, Desc(Faimena, 0)),
                "Faimena made an empty-board Winda on our own setup turn");

            Fixture shortCost = new Fixture();
            shortCost.Duel.Player = 1;
            ClientCard invalidFaimena = shortCost.Add(Faimena, CardLocation.Hand);
            shortCost.Add(Wendi, CardLocation.Hand);
            Require(!shortCost.AI.OnSelectEffectYn(invalidFaimena, Desc(Faimena, 0)),
                "Faimena counted its discarded self as a remaining Fusion material");

            Fixture noLock = new Fixture();
            noLock.Duel.Player = 1;
            ClientCard noLockFaimena = noLock.Add(Faimena, CardLocation.Hand);
            noLock.Add(Wendi, CardLocation.Hand);
            noLock.Add(Veiler, CardLocation.Hand);
            Require(!noLock.AI.OnSelectEffectYn(noLockFaimena, Desc(Faimena, 0)),
                "Faimena spent itself on an empty-board Construct instead of preserving turn-zero interaction");
        });

        Run("Resolved Fuwalos also shortens Extra Deck extension", () =>
        {
            Fixture f = new Fixture();
            f.Add(Winda, CardLocation.MonsterZone);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(MaxxC, CardLocation.Hand);
            ClientCard fusion = f.Add(Fusion, CardLocation.Hand);
            IList<int> resolved = (IList<int>)typeof(DefaultExecutor)
                .GetField("enemyResolvedEffectIdList", Flags).GetValue(f.Executor);
            resolved.Add(42141493);
            Require(!f.AI.OnSelectEffectYn(fusion, 0),
                "The executor ignored Fuwalos after reaching a functional board");
        });

        Run("One response covers a chain instead of spending Veiler and Shekhinaga", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            ClientCard enemy = f.Add(20001443, CardLocation.MonsterZone, 1);
            f.Chain(enemy, false);
            ClientCard veiler = f.Add(Veiler, CardLocation.Hand);
            ClientCard shekhinaga = f.Add(74822425, CardLocation.MonsterZone);
            f.Add(Wendi, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(veiler, 0), "Veiler did not answer the live monster effect");
            Require(!f.AI.OnSelectEffectYn(shekhinaga, 0),
                "Shekhinaga duplicated Veiler on the same chain link");
        });

        Run("A negated Lev route can be abandoned for an independent Void starter", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(lev, 0), "Opening Lev was not accepted");
            f.EndChain();
            f.Duel.CurrentChain.Clear();
            f.Duel.CurrentChainInfo.Clear();
            ClientCard voidCard = f.Add(Void, CardLocation.Hand);
            f.Add(Wendi, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(voidCard, 0),
                "The executor continued a failed Lev assumption instead of using Void");
        });

        Run("Winda prevents Cartesia from extending our own completed board", () =>
        {
            Fixture f = new Fixture();
            f.Add(Winda, CardLocation.MonsterZone);
            f.Duel.LastSummonPlayer = 0;
            f.Executor.OnSpSummoned();
            ClientCard cartesia = f.Add(95515789, CardLocation.MonsterZone);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(MaxxC, CardLocation.Hand);
            Require(!f.AI.OnSelectEffectYn(cartesia, 0),
                "Cartesia ignored the active Winda restriction");
        });

        Run("Limited Extra Deck state selects the sole legal Fusion", () =>
        {
            Fixture f = new Fixture();
            ClientCard fusion = f.Add(Fusion, CardLocation.SpellZone);
            f.Chain(fusion, true);
            Is(f.Select(HintMsg.SpSummon, Card(Apkallone, CardLocation.Extra)),
                Apkallone, "The executor assumed an unavailable Extra Deck monster");
        });
    }

    private static void ParseDeck(string path)
    {
        IList<int> section = null;
        foreach (string raw in File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (line == "#main") { section = MainDeck; continue; }
            if (line == "#extra") { section = ExtraDeck; continue; }
            if (line == "!side") { section = SideDeck; continue; }
            int id;
            if (section != null && int.TryParse(line, out id)) section.Add(id);
        }
        Require(MainDeck.Count == 40, "Expected the supplied 40-card Main Deck; got " + MainDeck.Count);
        Require(ExtraDeck.Count == 15, "Expected 15 Extra Deck cards; got " + ExtraDeck.Count);
        Require(SideDeck.Count == 9, "Expected the supplied 9-card Side Deck; got " + SideDeck.Count);
    }

    private static string Hash(string path)
    {
        using (FileStream stream = File.OpenRead(path))
        using (SHA256 sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    // Some tests deliberately repeat a spent or blocked offer. A rejected
    // action must leave the next target and response available.
    private static void InterruptedOpenings()
    {
        Run("Resolved Shifter delays Lev until the following turn ends", () =>
        {
            var f = new Fixture();
            ResolveHandTrap(f, DimensionShifter, false);
            var lev = f.Add(Lev, CardLocation.Hand);
            Require(!f.AI.OnSelectEffectYn(lev, Desc(Lev, 0)), "Lev sent into Shifter");
            f.Duel.Turn++;
            f.AI.OnNewTurn();
            var knight = f.Add(Armageddon, CardLocation.MonsterZone);
            Require(!f.AI.OnSelectEffectYn(knight, 0), "Shifter expired early");
            f.Duel.Turn++;
            f.AI.OnNewTurn();
            Require(f.AI.OnSelectEffectYn(lev, Desc(Lev, 0)), "Lev remained blocked");
        });

        Run("Negated Shifter and Droll leave the starter and Mesh search live", () =>
        {
            var f = new Fixture();
            ResolveHandTrap(f, DimensionShifter, true);
            ResolveHandTrap(f, Droll, true);
            Require(f.AI.OnSelectEffectYn(f.Add(Lev, CardLocation.Hand), Desc(Lev, 0)), "Lev refused");
            f.EndChain();
            Require(f.AI.OnSelectEffectYn(f.Add(Mesh, CardLocation.MonsterZone), Desc(Mesh, 1)),
                "Negated Droll blocked Mesh");
        });

        Run("Droll stops deck searches but preserves Void grave recovery", () =>
        {
            var f = new Fixture();
            ResolveHandTrap(f, Droll, false);
            var mesh = f.Add(Mesh, CardLocation.MonsterZone);
            var hedge = f.Add(Hedgehog, CardLocation.Grave);
            var recovery = f.Add(Void, CardLocation.Grave);
            f.Add(Evil, CardLocation.Grave);
            f.Add(Dragon, CardLocation.Hand);
            Require(!f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)), "Paid for a blocked search");
            Require(!f.AI.OnSelectEffectYn(hedge, Desc(Hedgehog, 1)), "Hedgehog searched under Droll");
            Require(!f.AI.OnSelectEffectYn(f.Add(Void, CardLocation.Hand), Desc(Void, 0)), "Revealed into Droll");
            Require(f.AI.OnSelectEffectYn(recovery, Desc(Void, 1)), "Droll blocked grave recovery");
            f.EndChain();
            f.Duel.Turn++;
            f.AI.OnNewTurn();
            Require(f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)), "Droll survived turn end");
        });

        Run("Void resolves Infernoid Evil recovery without a leftover selection", () =>
        {
            var f = new Fixture();
            var recovery = f.Add(Void, CardLocation.Grave);
            var evil = f.Add(Evil, CardLocation.Grave);
            Require(f.AI.OnSelectEffectYn(recovery, Desc(Void, 1)), "Recovery refused");
            f.Chain(recovery, true);
            Is(f.Select(HintMsg.AddToHand, evil), Evil, "Wrong recovery");
            Require(!f.AI.HaveSelectedCards(), "Void left a queued selector");
        });

        Run("Disabled Mesh keeps its search until enabled", () =>
        {
            var f = new Fixture();
            var mesh = f.Add(Mesh, CardLocation.MonsterZone);
            Set(mesh, "Disabled", 1);
            Require(!f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)), "Paid 800 while disabled");
            Set(mesh, "Disabled", 0);
            Require(f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)), "Search spent on rejection");
        });

        Run("Setting Mesh during resolution resets that field copy's search", () =>
        {
            var f = new Fixture();
            var mesh = f.Add(Mesh, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)), "First search refused");
            f.Chain(mesh, true);
            mesh.Position = (int)CardPosition.FaceDownDefence;
            f.AI.OnPosChange(mesh, (int)CardPosition.FaceUpAttack, mesh.Position);
            Is(f.Select(HintMsg.AddToHand, Card(Lev, CardLocation.Deck)), Lev, "Old link lost its search");
            f.EndChain();
            mesh.Position = (int)CardPosition.FaceUpAttack;
            f.AI.OnPosChange(mesh, (int)CardPosition.FaceDownDefence, mesh.Position);
            Require(f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)), "Reset copy kept its spent flag");
            f.EndChain();
            Require(!f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)), "Search repeated without another reset");
        });

        Run("Beast draws into its discard with no starting hand", () =>
        {
            var f = new Fixture();
            var beast = f.Add(Beast, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(beast, Desc(Beast, 0)), "Empty hand blocked the draw");
        });

        Run("The resolving Beast discards live Squamata over Ash", () =>
        {
            var f = new Fixture();
            var beast = f.Add(Beast, CardLocation.MonsterZone);
            var ash = f.Add(Ash, CardLocation.Hand);
            var squamata = f.Add(Squamata, CardLocation.Hand);
            f.Chain(beast, true);
            Is(f.Select(HintMsg.Discard, ash, squamata), Squamata, "Lost a live trigger");
        });

        Run("Disabled Beast keeps its shared use until enabled", () =>
        {
            var f = new Fixture();
            var beast = f.Add(Beast, CardLocation.MonsterZone);
            f.Add(Squamata, CardLocation.Hand);
            Set(beast, "Disabled", 1);
            Require(!f.AI.OnSelectEffectYn(beast, Desc(Beast, 0)), "Disabled Beast accepted");
            Set(beast, "Disabled", 0);
            Require(f.AI.OnSelectEffectYn(beast, Desc(Beast, 0)), "Use spent on rejection");
            f.EndChain();
            f.Move(beast, CardLocation.Grave);
            Require(!f.AI.OnSelectEffectYn(beast, Desc(Beast, 1)), "Beast used both effects");
            f.Duel.Turn++;
            f.AI.OnNewTurn();
            Require(f.AI.OnSelectEffectYn(beast, Desc(Beast, 1)), "Beast stayed spent");
        });

        Run("Droll stops Beast and copying Beast until turn end", () =>
        {
            var f = new Fixture();
            ResolveHandTrap(f, Droll, false);
            var beast = f.Add(Beast, CardLocation.Grave);
            var grysta = f.Add(Grysta, CardLocation.MonsterZone);
            Require(!f.AI.OnSelectEffectYn(beast, Desc(Beast, 1)), "Beast accepted under Droll");
            Require(!f.AI.OnSelectEffectYn(grysta, Desc(Grysta, 0)), "Copied an unusable draw");
            f.Duel.Turn++;
            f.AI.OnNewTurn();
            Require(f.AI.OnSelectEffectYn(grysta, Desc(Grysta, 0)), "Draw remained blocked");
            Is(f.Select(HintMsg.Target, beast), Beast, "Missed copy");
        });

        Run("Grysta follows the restricted copy offer before its chain link", () =>
        {
            var f = new Fixture();
            var grysta = f.Add(Grysta, CardLocation.MonsterZone);
            f.Add(Hedgehog, CardLocation.Grave);
            var squamata = f.Add(Squamata, CardLocation.Grave);
            var protectedMonster = f.Add(Beelze, CardLocation.MonsterZone, 1);
            var target = f.Add(CyberDragon, CardLocation.MonsterZone, 1);
            Require(f.AI.OnSelectEffectYn(grysta, Desc(Grysta, 0)), "Copy refused");
            Is(f.Select(HintMsg.Target, squamata), Squamata, "Copy ignored the offer");
            Is(f.Select(HintMsg.Destroy, protectedMonster, grysta, target), CyberDragon,
                "Copied Squamata missed the vulnerable monster");
            Require(!f.AI.HaveSelectedCards(), "Copy left a queued selector");
        });

        Run("Grysta selects a copy once when the link is already visible", () =>
        {
            var f = new Fixture();
            var grysta = f.Add(Grysta, CardLocation.MonsterZone);
            var squamata = f.Add(Squamata, CardLocation.Grave);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(f.AI.OnSelectEffectYn(grysta, Desc(Grysta, 0)), "Copy refused");
            f.Chain(grysta, false);
            Is(f.Select(HintMsg.Target, squamata), Squamata, "Copy target mismatch");
            Require(!f.AI.HaveSelectedCards(), "Grysta selected the same card twice");
        });

        Run("Squamata avoids a protected enemy in a mixed field offer", () =>
        {
            var f = new Fixture();
            var squamata = f.Add(Squamata, CardLocation.MonsterZone);
            var protectedMonster = f.Add(Beelze, CardLocation.MonsterZone, 1);
            var target = f.Add(CyberDragon, CardLocation.MonsterZone, 1);
            Require(f.AI.OnSelectEffectYn(squamata, Desc(Squamata, 0)), "Flip refused");
            Is(f.Select(HintMsg.Destroy, protectedMonster, squamata, target), CyberDragon, "Wrong target");
        });

        Run("Spent Lev cannot queue a second tribute", () =>
        {
            var f = new Fixture();
            var construct = f.Add(Construct, CardLocation.MonsterZone);
            var lev = f.Add(Lev, CardLocation.SpellZone);
            Require(f.AI.OnSelectEffectYn(lev, Desc(Lev, 1)), "First tribute rejected");
            Is(f.Select(HintMsg.Release, construct), Construct, "Wrong tribute");
            f.EndChain();
            Require(!f.AI.OnSelectEffectYn(lev, Desc(Lev, 1)), "Accepted twice");
            Require(!f.AI.HaveSelectedCards(), "Queued tribute on refusal");
        });

        foreach (bool disabled in new[] { false, true })
        {
            Run((disabled ? "Disabled" : "Spent") + " Shekhinaga keeps Veiler live", () =>
            {
                var f = new Fixture();
                f.Duel.Player = 1;
                var shekhinaga = f.Add(Shekhinaga, CardLocation.MonsterZone);
                f.Add(Wendi, CardLocation.Hand);
                if (disabled)
                    Set(shekhinaga, "Disabled", 1);
                else
                {
                    var first = f.Add(20001443, CardLocation.MonsterZone, 1);
                    first.IsSpecialSummoned = true;
                    f.Chain(first, false);
                    Require(f.AI.OnSelectEffectYn(shekhinaga, 0), "First negate declined");
                    f.EndChain();
                }
                var enemy = f.Add(20001443, CardLocation.MonsterZone, 1);
                enemy.IsSpecialSummoned = true;
                f.Chain(enemy, false);
                var veiler = f.Add(Veiler, CardLocation.Hand);
                Require(!f.AI.OnSelectEffectYn(shekhinaga, 0), "Unavailable negate accepted");
                Require(f.AI.OnSelectEffectYn(veiler, 0), "Veiler suppressed on rejection");
            });
        }
    }

    private static Fixture MeshRecovery(int life, bool fromExtra = true)
    {
        var f = new Fixture();
        f.Duel.Turn = 5;
        f.Bot.LifePoints = life;
        f.Add(Purulia, CardLocation.Hand);
        f.Add(ElFusion, CardLocation.SpellZone, 0, true);
        f.Add(Veiler, CardLocation.Grave);
        f.Add(Veiler, CardLocation.Grave);
        f.Add(Cartesia, CardLocation.Grave);
        f.Add(Mesh, CardLocation.MonsterZone).Position = (int)CardPosition.FaceUpDefence;
        var rampage = f.Add(Rampage, CardLocation.MonsterZone, 1);
        Set(rampage, "Attack", 4200);
        rampage.IsSpecialSummoned = true;
        f.Executor.OnMove(rampage, 1, (int)(fromExtra ? CardLocation.Extra : CardLocation.Grave),
            1, (int)CardLocation.MonsterZone);
        return f;
    }

    private static void RecoveryAndDrawWindows()
    {
        Run("Mesh spends 800 of 1100 LP to answer an Extra Deck attacker with Construct", () =>
        {
            var f = MeshRecovery(1100);
            var mesh = f.Bot.MonsterZone[0];
            Is(f.SelectIdle(Offer(f.Bot.SpellZone[0], 0), Offer(mesh, 1)), Mesh, "Missed emergency search");
            f.Bot.LifePoints -= 800;
            f.Chain(mesh, true);
            var fusion = Card(Fusion, CardLocation.Deck);
            Require(f.Select(HintMsg.AddToHand, Card(Lev, CardLocation.Deck),
                Card(Schism, CardLocation.Deck), fusion) == fusion, "Missed deck Fusion after paying");
            f.EndChain();
            var spell = f.Add(Fusion, CardLocation.Hand);
            Is(f.SelectIdle(Offer(f.Bot.SpellZone[0], 0), Offer(spell, 0)), Fusion, "Did not activate Fusion");
            f.Move(spell, CardLocation.SpellZone);
            f.Chain(spell, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Wendikuruhu), f.Extra(Winda), f.Extra(Construct)),
                Construct, "Did not take the battle removal line");
            var light = Card(Cartesia, CardLocation.Deck);
            var shaddoll = Card(Squamata, CardLocation.Deck);
            var selected = f.Select(HintMsg.FusionMaterial, 2, 2, mesh, shaddoll, light);
            Require(selected.Contains(light) && selected.Contains(shaddoll), "Spent Mesh instead of deck materials");
            var construct = f.Extra(Construct);
            var position = f.Executor.OnSelectPosition(Construct,
                new[] { CardPosition.FaceUpDefence, CardPosition.FaceUpAttack });
            Require(position == CardPosition.FaceUpAttack, "Construct cannot remove Rampage from Defense Position");
            f.Move(construct, CardLocation.MonsterZone);
            construct.IsSpecialSummoned = true;
            f.EndChain();
            f.Duel.Phase = DuelPhase.Battle;
            Require(f.Executor.OnSelectAttackTarget(construct, new[] { f.Enemy.MonsterZone[0] }) != null,
                "Construct declined the battle removal");
        });

        foreach (string blocked in new[] { "lethal payment", "revived target", "no LIGHT", "unavailable Fusion",
            "no Construct", "no battle", "draw lock", "no danger", "no spell space" })
        {
            Run("Low LP Mesh keeps its reserve with " + blocked, () =>
            {
                var f = MeshRecovery(blocked == "lethal payment" ? 800 : 1100, blocked != "revived target");
                if (blocked == "no LIGHT") f.Add(Cartesia, CardLocation.Grave);
                if (blocked == "unavailable Fusion") f.Add(Fusion, CardLocation.Grave);
                if (blocked == "no Construct")
                    while (f.Bot.HasInExtra(Construct)) f.Bot.ExtraDeck.Remove(f.Extra(Construct));
                if (blocked == "no battle") f.Duel.Phase = DuelPhase.Main2;
                if (blocked == "draw lock") ResolveHandTrap(f, Droll, false);
                if (blocked == "no danger") Set(f.Enemy.MonsterZone[0], "Attack", 900);
                if (blocked == "no spell space")
                    foreach (int spell in new[] { Lev, Schism, Resh, Void }) f.Add(spell, CardLocation.SpellZone, 0, true);
                Require(!f.AI.OnSelectEffectYn(f.Bot.MonsterZone[0], Desc(Mesh, 1)), "Spent the LP reserve");
                Require(!f.AI.HaveSelectedCards(), "A refused search queued a target");
            });
        }

        Run("Mesh rechecks the offered search after a change of board", () =>
        {
            var f = MeshRecovery(801);
            var mesh = f.Bot.MonsterZone[0];
            Require(f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)), "Rejected a nonlethal emergency payment");
            f.Bot.LifePoints = 1;
            f.Chain(mesh, true);
            var foe = f.Enemy.MonsterZone[0];
            f.Enemy.MonsterZone[0] = null;
            f.Executor.OnMove(foe, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
            Is(f.Select(HintMsg.AddToHand, Card(Fusion, CardLocation.Deck), Card(Schism, CardLocation.Deck)),
                Schism, "Stale emergency search after the Extra Deck monster left");
        });

        foreach (int id in new[] { Fuwalos, Purulia, MaxxC })
        {
            Run("Protect resolved draw effect " + id + " until an engine is available", () =>
            {
                var f = new Fixture();
                f.Duel.Player = 1;
                var droll = f.Add(Droll, CardLocation.Hand);
                f.Add(Faimena, CardLocation.Hand);
                ResolveHandTrap(f, id, false, 0);
                Require(!f.AI.OnSelectEffectYn(droll, 0), "Cut off our only source of new draws");
                f.Add(Lev, CardLocation.Hand);
                Require(f.AI.OnSelectEffectYn(droll, 0), "Rejection consumed Droll or ignored Lev");
            });
        }
        Run("A developed board can keep Droll after Maxx C", () =>
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            ResolveHandTrap(f, MaxxC, false, 0);
            f.Add(Winda, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(f.Add(Droll, CardLocation.Hand), 0), "Declined Droll behind Winda");
        });
        Run("Negated, opposing and expired draw effects never suppress Droll", () =>
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            var droll = f.Add(Droll, CardLocation.Hand);
            ResolveHandTrap(f, Fuwalos, false, 0);
            f.AI.OnNewTurn();
            ResolveHandTrap(f, Fuwalos, true, 0);
            ResolveHandTrap(f, MaxxC, false);
            Require(f.AI.OnSelectEffectYn(droll, 0), "Stale or negated draw protection");
        });
        Run("Resolved Droll keeps later draw hand traps for next turn", () =>
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            ResolveHandTrap(f, Droll, false, 0);
            foreach (int id in new[] { MaxxC, Fuwalos, Purulia })
                Require(!f.AI.OnSelectEffectYn(f.Add(id, CardLocation.Hand), 0), "Discarded under Droll");
        });
    }

    private static void IdleFusionRecovery()
    {
        foreach (bool hidden in new[] { false, true })
        {
            Run("An empty field allows Construct with Grysta and Veiler" +
                (hidden ? " in a face-down hand" : " with unqueried attributes"), () =>
            {
                var f = new Fixture();
                f.Add(Faimena, CardLocation.Hand, faceDown: hidden, unqueried: !hidden);
                var veiler = f.Add(Veiler, CardLocation.Hand, faceDown: hidden, unqueried: !hidden);
                var grysta = f.Add(Grysta, CardLocation.Hand, faceDown: hidden, unqueried: !hidden);
                var spell = f.Add(Fusion, CardLocation.Hand, faceDown: hidden, unqueried: !hidden);
                var ash = f.Add(Ash, CardLocation.Hand, faceDown: hidden, unqueried: !hidden);
                var menu = new MainPhase { CanEndPhase = true };
                menu.SummonableCards.Add(veiler);
                menu.SummonableCards.Add(ash);
                menu.MonsterSetableCards.Add(veiler);
                menu.MonsterSetableCards.Add(ash);
                menu.SpellSetableCards.Add(spell);
                menu.ActivableIndexes.Add(0);
                menu.ActivableCards.Add(spell);
                menu.ActivableDescs.Add(0);
                f.Duel.MainPhase = menu;
                var action = f.AI.OnSelectIdleCmd(menu);
                Require(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
                    "Ended with an empty board despite a legal Construct");
                f.Move(spell, CardLocation.SpellZone);
                f.Chain(spell, true);
                Is(f.Select(HintMsg.SpSummon, f.Extra(Anoyatyllis), f.Extra(Construct)),
                    Construct, "Lost the LIGHT route between activation and resolution");
                var pair = f.Select(HintMsg.FusionMaterial, 2, 2, grysta, veiler);
                Require(pair.Contains(grysta) && pair.Contains(veiler), "Wrong Construct materials");
            });
        }

        Run("A changed field attribute overrides the material's printed attribute", () =>
        {
            var f = new Fixture();
            var grysta = f.Add(Grysta, CardLocation.Hand, unqueried: true);
            var veiler = f.Add(Veiler, CardLocation.MonsterZone);
            Set(veiler, "Attribute", (int)CardAttribute.Dark);
            var group = new List<ClientCard> { grysta, veiler };
            var legal = typeof(Shaddoll_2025Executor).GetMethod("LegalMaterialGroup", Flags);
            Require(!(bool)legal.Invoke(f.Executor, new object[] { Construct, group }) &&
                (bool)legal.Invoke(f.Executor, new object[] { Winda, group }),
                "Printed LIGHT replaced an observed DARK attribute");
        });

        foreach (bool locked in new[] { false, true })
        {
            Run("A previously set El Fusion can convert Squamata and Wendi" +
                (locked ? " under Droll" : " with live searches"), () =>
            {
                var f = new Fixture();
                var spell = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
                f.Duel.Turn = 3;
                f.AI.OnNewTurn();
                f.AI.OnNewPhase();
                if (locked) ResolveHandTrap(f, Droll, false);
                var squamata = f.Add(Squamata, CardLocation.Hand, unqueried: true);
                var wendi = f.Add(Wendi, CardLocation.Hand, unqueried: true);
                Require(f.SelectIdle(new KeyValuePair<ClientCard, int>(spell, 0)) == spell,
                    "Ignored the offered set spell");
                spell.Position = (int)CardPosition.FaceUpAttack;
                f.Chain(spell, true);
                var target = f.Select(HintMsg.SpSummon, f.Extra(Winda), f.Extra(Wendikuruhu), f.Extra(Apkallone));
                var pair = f.Select(HintMsg.FusionMaterial, 2, 2, wendi, squamata);
                Require(pair.Contains(wendi) && pair.Contains(squamata), "Lost the chosen material pair");
                f.Move(wendi, CardLocation.Grave);
                f.Move(squamata, CardLocation.Grave);
                f.Move(target, CardLocation.MonsterZone);
                f.AI.OnChainSolved(1);
                f.Move(spell, CardLocation.Grave);
                f.EndChain();
                if (locked)
                    Require(!f.AI.OnSelectEffectYn(f.Add(Hedgehog, CardLocation.Grave), Desc(Hedgehog, 1)),
                        "Resolution granted a search through Droll");
            });
        }

        Run("A negated set Fusion retires its target before the next offered starter", () =>
        {
            var f = new Fixture();
            var spell = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
            f.Duel.Turn = 3;
            f.AI.OnNewTurn();
            f.AI.OnNewPhase();
            f.Add(Squamata, CardLocation.Hand);
            var wendi = f.Add(Wendi, CardLocation.Hand);
            Require(f.SelectIdle(new KeyValuePair<ClientCard, int>(spell, 0)) == spell,
                "Declined set Fusion before the interruption");
            spell.Position = (int)CardPosition.FaceUpAttack;
            f.Chain(spell, true);
            f.Duel.NegatedChainIndexList.Add(1);
            f.AI.OnChainSolved(1);
            f.Move(spell, CardLocation.Grave);
            f.EndChain();
            Require(f.Bot.GetMonsterCount() == 0 && f.Bot.Hand.Contains(wendi),
                "Predicted summon or materials leaked into observations");
            f.Move(wendi, CardLocation.Removed);
            var lev = f.Add(Lev, CardLocation.Hand);
            Require(f.SelectIdle(Offer(lev, 0)) == lev, "Replayed a failed Fusion over the new offer");
            f.Move(lev, CardLocation.SpellZone);
            f.Chain(lev, true);
            Is(f.Select(HintMsg.ToGrave, f.Extra(Apkallone), f.Extra(Evil)), Apkallone,
                "Stale Fusion target contaminated the new starter");
        });

        Run("A quiet second turn converts Dragon and a DARK material into lethal Winda", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 2;
            f.Enemy.LifePoints = 2100;
            var spell = f.Add(ElFusion, CardLocation.Hand);
            var dragon = f.Add(Dragon, CardLocation.Hand);
            var dark = f.Add(Squamata, CardLocation.Hand);
            Require(f.SelectIdle(new KeyValuePair<ClientCard, int>(spell, 0)) == spell,
                "Held the only available lethal summon");
            f.Move(spell, CardLocation.SpellZone);
            f.Chain(spell, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda)), Winda, "Missed lethal Winda");
            var pair = f.Select(HintMsg.FusionMaterial, 2, 2, dark, dragon);
            Require(pair.Contains(dragon) && pair.Contains(dark), "Missing DARK fusion material");
            var position = f.Executor.OnSelectPosition(Winda,
                new[] { CardPosition.FaceUpDefence, CardPosition.FaceUpAttack });
            Require(position == CardPosition.FaceUpAttack, "Lethal Winda entered defense");
        });
    }


    private static void PlannerLifetime()
    {
        Run("Disconnect cancels the existing search and clears the committed materials", () =>
        {
            var f = new Fixture();
            var spell = f.Add(ElFusion, CardLocation.Hand);
            f.Add(Squamata, CardLocation.Hand);
            f.Add(Wendi, CardLocation.Hand);
            f.SelectIdle(new KeyValuePair<ClientCard, int>(spell, 0));
            var type = typeof(Shaddoll_2025Executor);
            var active = type.GetField("_openingCommit", Flags);
            Require(active.GetValue(f.Executor) != null, "Expected a committed Fusion");
            var budget = type.GetMethod("DecisionBudget", Flags).Invoke(f.Executor, null);
            type.GetMethod("OnPlannerDisconnected", Flags).Invoke(f.Executor, new object[] { null });
            Require((bool)budget.GetType().GetProperty("Expired", Flags).GetValue(budget, null),
                "A retired budget remained active");
            Require(active.GetValue(f.Executor) == null &&
                type.GetField("_planningMenu", Flags).GetValue(f.Executor) == null,
                "Disconnected planner retained an offer");
        });

        Run("A saturated planner consumes its deadline once and preserves both permits", () =>
        {
            var f = new Fixture();
            var type = typeof(Shaddoll_2025Executor);
            var gate = (System.Threading.SemaphoreSlim)type.GetField("SearchSlots", Flags).GetValue(null);
            int held = 0;
            try
            {
                while (gate.Wait(0)) held++;
                Require(held == 2, "Earlier searches leaked a permit");
                var watch = Stopwatch.StartNew();
                var budget = type.GetMethod("DecisionBudget", Flags).Invoke(f.Executor, null);
                var run = budget.GetType().GetMethod("Run", Flags).MakeGenericMethod(typeof(object));
                bool entered = false;
                Func<object> search = () => { entered = true; return new object(); };
                Require(run.Invoke(budget, new object[] { search }) == null, "Entered without capacity");
                gate.Release();
                held--;
                Require(run.Invoke(budget, new object[] { search }) == null && !entered,
                    "A later phase restarted an expired search");
                Require(watch.ElapsedMilliseconds < 2000, "Saturated planner exceeded the bounded wait");
            }
            finally
            {
                if (held > 0) gate.Release(held);
            }
            Require(gate.CurrentCount == 2, "Queue timeout damaged the gate");
        });
    }

    private static Fixture FirstMeshWithVoid(int life, bool spare)
    {
        var f = new Fixture();
        f.Bot.LifePoints = life;
        f.Add(Lev, CardLocation.SpellZone);
        f.Add(Void, CardLocation.Hand);
        f.Add(Ash, CardLocation.Hand);
        f.Add(Veiler, CardLocation.Hand);
        f.Add(Droll, CardLocation.Hand);
        f.Move(f.Extra(Apkallone), CardLocation.Removed);
        f.Add(Squamata, CardLocation.Removed);
        f.Add(Grysta, CardLocation.Removed);
        f.Move(f.Extra(Mesh), CardLocation.MonsterZone);
        if (!spare)
            f.Move(f.Extra(Mesh), CardLocation.Removed);
        return f;
    }

    private static ClientCard FirstMeshSearch(Fixture f)
    {
        var mesh = f.Bot.GetMonsters().Single();
        Require(f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)), "Declined the first safe search");
        f.Bot.LifePoints -= 800;
        f.Chain(mesh, true);
        var selected = f.Select(HintMsg.AddToHand, Card(Schism, CardLocation.Deck),
            Card(Wendi, CardLocation.Deck), Card(Resh, CardLocation.Deck),
            Card(ElFusion, CardLocation.Deck), Card(Void, CardLocation.Deck));
        var result = f.Add(selected.Id, CardLocation.Hand);
        f.AI.OnChainSolved(1);
        f.EndChain();
        return result;
    }

    private static void ObserveArrival(Fixture f, int id, bool revived, bool success)
    {
        var card = f.Extra(id);
        if (revived) f.Move(card, CardLocation.Grave);
        f.Move(card, CardLocation.MonsterZone);
        if (!success)
        {
            f.Move(card, CardLocation.Grave);
            return;
        }
        f.Duel.LastSummonPlayer = 0;
        f.Duel.LastSummonedCards.Clear();
        f.Duel.LastSummonedCards.Add(card);
        f.AI.OnSpSummoned();
    }

    private static void CheckExtraRestriction(Fixture f, bool locked)
    {
        var type = typeof(Shaddoll_2025Executor);
        var opening = type.GetMethod("ReadOpeningState", Flags).Invoke(f.Executor, null);
        var control = type.GetMethod("ReadControlState", Flags).Invoke(f.Executor, null);
        var continuations = (IEnumerable)type.GetMethod("GrystaContinuations", Flags)
            .Invoke(null, new object[] { opening });
        Require(continuations.Cast<object>().Any() != locked, "Incorrect Grave Fusion availability");
        foreach (var key in new[] { "LevStart", "Tribute" })
        {
            Require((bool)control.GetType().GetField(key, Flags).GetValue(control) != locked,
                "Incorrect Lev availability for " + key);
        }
        var lev = f.Add(Lev, CardLocation.Hand);
        Require(f.AI.OnSelectEffectYn(lev, Desc(Lev, 0)) != locked, "Incorrect Lev offer response");
    }

    private static void ExtraSummonRestrictions()
    {
        Run("Granguignol from Extra cannot earn a Grysta follow-up after Construct", () =>
        {
            var f = new Fixture();
            f.Add(Cartesia, CardLocation.Grave);
            f.Add(Dragon, CardLocation.Grave);
            ObserveArrival(f, Granguignol, false, true);
            f.Add(Grysta, CardLocation.Hand, faceDown: true);
            f.Add(Veiler, CardLocation.Hand, faceDown: true);
            var spell = f.Add(Fusion, CardLocation.Hand, faceDown: true);
            var menu = new MainPhase { CanEndPhase = true };
            menu.ActivableIndexes.Add(0);
            menu.ActivableCards.Add(spell);
            menu.ActivableDescs.Add(0);
            f.Duel.MainPhase = menu;
            var action = f.AI.OnSelectIdleCmd(menu);
            var plan = typeof(Shaddoll_2025Executor).GetField("_openingCommit", Flags).GetValue(f.Executor);
            Require(plan != null && action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
                "Failed to activate Shaddoll Fusion");
            Require((int)plan.GetType().GetField("FirstTarget", Flags).GetValue(plan) == Construct,
                "Failed to commit Construct");
            Require((int)plan.GetType().GetField("GrystaFusion", Flags).GetValue(plan) == 0,
                "Credited a prohibited Grysta Fusion after Granguignol");
        });

        foreach (var kind in new[] { "successful", "negated", "revived", "prior turn", "Shaddoll" })
        {
            Run("Grysta and Lev honor Extra Deck history after a " + kind + " summon", () =>
            {
                var f = new Fixture();
                f.Add(Cartesia, CardLocation.Grave);
                f.Add(Dragon, CardLocation.Grave);
                f.Add(Grysta, CardLocation.Grave);
                ObserveArrival(f, kind == "Shaddoll" ? Construct : Granguignol,
                    kind == "revived", kind != "negated");
                if (kind == "prior turn")
                {
                    f.Duel.Turn++;
                    f.AI.OnNewTurn();
                }
                CheckExtraRestriction(f, kind == "successful");
            });
        }
    }

    private static void AlternateControlLines()
    {
        Run("Mesh leaves a newly sent Hedgehog available for its Wendi search", () =>
        {
            var f = new Fixture();
            var mesh = f.Extra(Mesh);
            f.Move(mesh, CardLocation.Grave);
            var construct = f.Extra(Construct);
            f.Move(construct, CardLocation.MonsterZone);
            var other = f.Add(Dragon, CardLocation.Grave);
            var hedgehog = f.Add(Hedgehog, CardLocation.Grave);
            f.Chain(construct, true);
            f.Executor.OnMove(hedgehog, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Grave);
            f.Chain(mesh, true);
            Require(f.Select(HintMsg.SpSummon, hedgehog, other) == other,
                "Removed Hedgehog before its trigger window");
            f.Move(other, CardLocation.MonsterZone);
            f.EndChain();
            Require(f.AI.OnSelectEffectYn(hedgehog, Desc(Hedgehog, 1)), "Lost the Hedgehog trigger");
            f.Chain(hedgehog, true);
            Is(f.Select(HintMsg.AddToHand, Card(Squamata, CardLocation.Deck),
                Card(Wendi, CardLocation.Deck)), Wendi, "Missed the available WIND material");
        });

        Run("An optional Mathematician starter sends the offered level-four Squamata", () =>
        {
            const int mathematician = 41386308;
            var f = new Fixture();
            var starter = f.Add(mathematician, CardLocation.MonsterZone);
            Require(!f.AI.OnSelectEffectYn(starter, Desc(mathematician, 1)),
                "Mistook a draw description for the summon effect");
            Require(f.AI.OnSelectEffectYn(starter, Desc(mathematician, 0)),
                "Declined the summon trigger");
            f.Chain(starter, true);
            Is(f.Select(HintMsg.ToGrave, Card(Grysta, CardLocation.Deck),
                Card(Squamata, CardLocation.Deck), Card(Wendi, CardLocation.Deck)),
                Squamata, "Missed the starter send");
        });

        Run("Mathematician distinguishes a grave draw from its summon and respects Droll", () =>
        {
            const int mathematician = 41386308;
            var f = new Fixture();
            var starter = f.Add(mathematician, CardLocation.Grave);
            Require(!f.AI.OnSelectEffectYn(starter, Desc(mathematician, 0)),
                "Used the summon effect in the grave");
            Require(f.AI.OnSelectEffectYn(starter, Desc(mathematician, 1)),
                "Missed the battle-destruction draw");
            ResolveHandTrap(f, Droll, false);
            Require(!f.AI.OnSelectEffectYn(starter, Desc(mathematician, 1)),
                "Tried to draw through Droll");
        });

        Run("An interrupted Knight keeps the Apkallone route over trading with an equal attacker", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 2;
            f.Add(Armageddon, CardLocation.MonsterZone, 1);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(Squamata, CardLocation.Hand);
            f.Add(Beast, CardLocation.Hand);
            var knight = f.Add(Armageddon, CardLocation.MonsterZone);
            f.Chain(knight, true);
            f.Duel.NegatedChainIndexList.Add(1);
            f.AI.OnChainSolved(1);
            f.EndChain();
            var lev = f.Add(Lev, CardLocation.Hand);
            Require(f.SelectIdle(Offer(lev, 0)) == lev, "No recovery after the negation");
            f.Move(lev, CardLocation.SpellZone);
            f.Chain(lev, true);
            Is(f.Select(HintMsg.ToGrave, f.Extra(Perfume), f.Extra(Apkallone), f.Extra(Evil)),
                Apkallone, "Gave up the control route to beat a 1400 ATK attacker");
        });

        Run("An isolated spell reveal establishes Schism materials through Squamata", () =>
        {
            var f = new Fixture();
            var spell = f.Add(Void, CardLocation.Hand);
            var el = f.Add(ElFusion, CardLocation.Hand);
            f.Add(Ash, CardLocation.Hand);
            f.Add(Veiler, CardLocation.Hand);
            f.Add(Droll, CardLocation.Hand);
            Require(f.SelectIdle(Offer(spell, 0)) == spell, "Did not take the available reveal");
            f.Move(spell, CardLocation.SpellZone);
            f.Chain(spell, false);
            Require(f.Select(HintMsg.Confirm, el) == el, "Lost the spell reveal");
            f.Chain(spell, true);
            Is(f.Select(HintMsg.AddToHand, Card(Schism, CardLocation.Deck),
                Card(Resh, CardLocation.Deck)), Schism, "Missed the trap");
            Is(f.Select(HintMsg.AddToHand, Card(Grysta, CardLocation.Deck), Card(Wendi, CardLocation.Deck),
                Card(Squamata, CardLocation.Deck)), Squamata, "Chose a discard with no live Fusion");
            f.Add(Schism, CardLocation.Hand);
            f.Add(Squamata, CardLocation.Hand);
            Is(f.Select(HintMsg.Discard, f.Bot.Hand.ToArray()), Squamata, "No access to Wendi");
        });

        Run("A trap reveal keeps its identity after the first Void subgroup choice", () =>
        {
            var f = new Fixture();
            var spell = f.Add(Void, CardLocation.Hand);
            var trap = f.Add(Schism, CardLocation.Hand);
            f.Add(Ash, CardLocation.Hand);
            f.Add(Veiler, CardLocation.Hand);
            f.Add(Droll, CardLocation.Hand);
            Require(f.SelectIdle(Offer(spell, 0)) == spell, "Did not take the available reveal");
            f.Move(spell, CardLocation.SpellZone);
            f.Chain(spell, false);
            Require(f.Select(HintMsg.Confirm, trap) == trap, "Lost the trap reveal");
            f.Chain(spell, true);
            Is(f.Select(HintMsg.AddToHand, Card(Lev, CardLocation.Deck),
                Card(ElFusion, CardLocation.Deck)), Lev, "Missed the available starter");
            Is(f.Select(HintMsg.AddToHand, Card(Squamata, CardLocation.Deck),
                Card(Grysta, CardLocation.Deck)), Grysta, "A selected Spell replaced the revealed Trap");
            f.Add(Lev, CardLocation.Hand);
            f.Add(Grysta, CardLocation.Hand);
            Is(f.Select(HintMsg.Discard, f.Bot.Hand.ToArray()), Grysta, "Discarded useful interaction");
        });

        Run("A spare Mesh and two safe payments allow Void to reveal El Fusion", () =>
        {
            var f = FirstMeshWithVoid(8000, true);
            var el = FirstMeshSearch(f);
            Is(el, ElFusion, "Did not plan the spell reveal");
            var spell = f.Bot.Hand.Single(c => c.IsCode(Void));
            var lev = f.Bot.GetSpells().Single();
            Require(f.SelectIdle(Offer(lev, 1), Offer(spell, 0)) == spell,
                "Tributed Mesh before resolving Void");
            f.Move(spell, CardLocation.SpellZone);
            f.Chain(spell, false);
            Require(f.Select(HintMsg.Confirm, el) == el, "Wrong spell reveal");
            f.Chain(spell, true);
            var chosen = f.Select(HintMsg.AddToHand, 2, 2,
                Card(Wendi, CardLocation.Deck), Card(Schism, CardLocation.Deck),
                Card(Resh, CardLocation.Deck), Card(Grysta, CardLocation.Deck));
            Has(chosen, Wendi, "Missing WIND material");
            Has(chosen, Resh, "Missing grave setup");
            f.Add(Wendi, CardLocation.Hand);
            f.Add(Resh, CardLocation.Hand);
            Is(f.Select(HintMsg.Discard, f.Bot.Hand.ToArray()), Resh, "Did not prepare the flip");
        });

        Run("A low life reserve or missing second Mesh favors the single-search route", () =>
        {
            foreach (var f in new[] { FirstMeshWithVoid(2100, true), FirstMeshWithVoid(8000, false) })
                Require(FirstMeshSearch(f).IsCode(Wendi, Schism),
                    "Risked a second Mesh without the resources to pay for it");
        });

        Run("Droll after paying Mesh retires the next search without refunding LP", () =>
        {
            var f = FirstMeshWithVoid(8000, true);
            FirstMeshSearch(f);
            ResolveHandTrap(f, Droll, false);
            var spell = f.Bot.Hand.Single(c => c.IsCode(Void));
            Require(!f.AI.OnSelectEffectYn(spell, Desc(Void, 0)), "Revealed into a resolved search lock");
            Require(f.Bot.LifePoints == 7200, "Paid cost was lost");
        });
    }


    private static void ResolveHandTrap(Fixture f, int id, bool negated, int controller = 1)
    {
        var card = f.Add(id, CardLocation.Hand, controller);
        f.Chain(card, true);
        if (controller == 0) f.Move(card, CardLocation.Grave);
        if (negated)
            f.Duel.NegatedChainIndexList.Add(1);
        f.AI.OnChainSolved(1);
        f.EndChain();
    }

    private static int Main(string[] args)
    {
        if (args.Length != 3) return 2;
        bool passed = false;
        Dictionary<string, object> report = new Dictionary<string, object>();
        try
        {
            WindBot.Config.Load(new string[0]);
            NamedCardsManager.Init(Path.GetFullPath(args[0]));
            ParseDeck(args[1]);
            Decisions();
            InterruptedOpenings();
            RecoveryAndDrawWindows();
            IdleFusionRecovery();
            PlannerLifetime();
            AlternateControlLines();
            ExtraSummonRestrictions();
            report["databaseSha256"] = Hash(args[0]);
            report["deckSha256"] = Hash(args[1]);
            report["executableSha256"] = Hash(typeof(Executor).Assembly.Location);
            report["mainCount"] = MainDeck.Count;
            report["extraCount"] = ExtraDeck.Count;
            report["sideCount"] = SideDeck.Count;
            report["results"] = Results;
            report["levComboEvidence"] = LevComboEvidence;
            report["evidence"] = "Deterministic compiled-executor route replay using the selected script semantics; no Lua engine execution.";
            passed = Results.All(result => (bool)result["passed"]);
        }
        catch (Exception error)
        {
            report["error"] = error.ToString();
            Console.Error.WriteLine(error);
        }
        report["format"] = "windbot-shaddoll-2025-check-v1";
        report["passed"] = passed;
        File.WriteAllText(args[2], new JavaScriptSerializer().Serialize(report));
        Console.WriteLine((passed ? "PASS " : "FAIL ") + Results.Count + " Shaddoll 2025 focused checks.");
        return passed ? 0 : 1;
    }
}
