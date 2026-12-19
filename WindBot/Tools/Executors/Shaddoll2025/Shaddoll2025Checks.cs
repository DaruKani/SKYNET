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
internal static class Shaddoll2025Checks
{
    private const int Wendi = 51023024, Grysta = 95072744, Beast = 3717252;
    private const int Dragon = 77723643, Squamata = 30328508, Hedgehog = 4939890;
    private const int Ariel = 97518132, Veiler = 97268402, MaxxC = 23434538;
    private const int Void = 61345801, ElFusion = 6417578, Lev = 34950192;
    private const int Fusion = 44394295, Schism = 21011044, Droll = 94145021;
    private const int Resh = 23912837, Evil = 97051536, Purulia = 84192580;
    private const int Mesh = 32467459, Construct = 20366274, Apkallone = 50907446;
    private const int Shekhinaga = 74822425, Perfume = 81196066;
    private const int Wendikuruhu = 8852158, Winda = 94977269;
    private const int Armageddon = 28985331, Ash = 14558127, LinkConstruct = 86938484;
    private const int Faimena = 1498449, Scheiren = 572850, Cartesia = 95515789;
    private const int Granguignol = 24915933;
    private const int BlueEyes = 89631139, BlueEyesAlternative = 38517737;
    private const int BlueEyesSpiritDragon = 59822133;
    private const int CyberDragon = 70095154;
    private const int DramaticRescue = 5059914, RakshasaFormation = 57283005, TriangleEcstasy = 27533198;
    private const int AmazonessFighter = 44618916, AmazonessSpellcaster = 70612015;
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
        internal readonly Shaddoll2025Executor Executor;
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
                Deck = "Shaddoll2025",
                Dialog = "default"
            }), Duel);
            Executor = new Shaddoll2025Executor(AI, Duel);
            AI.Executor = Executor;
            Executor.Deck = "AI_Shaddoll2025";
            AI.OnNewTurn();
            AI.OnNewPhase();
        }

        internal ClientCard Add(int id, CardLocation location, int controller = 0, bool faceDown = false)
        {
            ClientCard card = Card(id, location, faceDown);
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

        internal void Chain(ClientCard card, bool resolving, int effect = 0)
        {
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.CurrentChain.Add(card);
            Duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, Desc(card.Id, effect)));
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
                main.ActivableCards.Add(card);
                main.ActivableDescs.Add(description);
                card.ActionActivateIndex[description] = i;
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

    // Change only this fixture's public description, never the shared database object.
    private static void WithText(ClientCard card, string text)
    {
        if (card.IsMonster()) Set(card, "Type", (int)CardType.Monster | (int)CardType.Effect);
        var source = card.Data ?? NamedCard.Get(BlueEyes);
        var copy = (NamedCard)typeof(object).GetMethod("MemberwiseClone", Flags).Invoke(source, null);
        typeof(NamedCard).GetProperty("Description", Flags).SetValue(copy, text, null);
        typeof(ClientCard).GetProperty("Data", Flags).SetValue(card, copy, null);
    }

    private static ClientCard Card(int id, CardLocation location, bool faceDown = false)
    {
        int position = (int)(faceDown ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack);
        ClientCard card = new ClientCard(id, location, 0, position) { Controller = 0 };
        // The offline database predates these cards. Supply only the public
        // clauses needed for the synthetic prompts when text is absent.
        if (card.Data == null)
        {
            CardType type = CardType.Monster | CardType.Effect;
            string text;
            switch (id)
            {
                case DramaticRescue:
                    type = CardType.Trap;
                    text = "Target 1 monster on the field; Special Summon 1 monster from your Deck.";
                    break;
                case RakshasaFormation:
                    type = CardType.Spell | CardType.QuickPlay;
                    text = "Target 1 monster in your GY; Special Summon it.";
                    break;
                case TriangleEcstasy:
                    type |= CardType.Fusion;
                    text = "Once per turn (Quick Effect): You can destroy all Spells/Traps your opponent controls.";
                    break;
                case AlluringDance:
                    text = "If this card is in your hand (Quick Effect): You can Special Summon this card. " +
                        "If this card is Normal or Special Summoned: You can add 1 Spell/Trap from your Deck.";
                    break;
                case AmazonessFighter:
                    text = "If this card is added to your hand: You can Special Summon it. " +
                        "If this card is Special Summoned: You can Set 1 Spell/Trap. " +
                        "During damage calculation: You can prevent battle damage. You can only use each effect once per turn.";
                    break;
                case AmazonessSpellcaster:
                    text = "If this card is Normal or Special Summoned: You can add 1 monster. " +
                        "During your Main Phase: You can Fusion Summon 1 Fusion Monster. " +
                        "During damage calculation: You can banish this card from your GY; switch ATK. " +
                        "You can only use each effect once per turn.";
                    break;
                default: throw new InvalidOperationException("Missing database card " + id);
            }
            Set(card, "Type", (int)type);
            WithText(card, text);
            return card;
        }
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

    private static ClientCard BattleResh(Fixture f, bool properWinda, bool secondSummon)
    {
        f.Duel.Player = 1;
        f.Duel.Turn = 2;
        f.Duel.Phase = DuelPhase.Battle;
        f.AI.OnNewTurn();
        ClientCard resh = f.Add(Resh, CardLocation.SpellZone, 0, true);
        f.Add(Beast, CardLocation.Grave);
        ClientCard winda = f.Extra(Winda);
        if (properWinda)
            f.Move(winda, CardLocation.MonsterZone);
        f.Move(winda, CardLocation.Grave);
        ClientCard grysta = f.Add(Grysta, CardLocation.MonsterZone);
        f.Add(AmazonessFighter, CardLocation.MonsterZone, 1);
        f.Chain(f.Add(DramaticRescue, CardLocation.SpellZone, 1), false);
        f.Duel.CurrentChainInfo[0].Targets.Add(grysta);
        if (secondSummon)
        {
            ClientCard fusion = f.Add(ElFusion, CardLocation.SpellZone);
            f.Duel.CurrentChain.Add(fusion);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(fusion, 0, 0));
            ClientCard formation = f.Add(RakshasaFormation, CardLocation.SpellZone, 1);
            f.Duel.CurrentChain.Add(formation);
            ChainInfo revival = new ChainInfo(formation, 1, Desc(RakshasaFormation, 0));
            revival.Targets.Add(f.Add(AmazonessSpellcaster, CardLocation.Removed, 1));
            f.Duel.CurrentChainInfo.Add(revival);
            f.Duel.LastChainPlayer = 1;
        }
        return resh;
    }

    private static bool WouldSetResh(Fixture f)
    {
        MainPhase menu = new MainPhase { CanEndPhase = true };
        ClientCard resh = f.Bot.Hand.FirstOrDefault(c => c.IsCode(Resh)) ?? f.Add(Resh, CardLocation.Hand);
        menu.SpellSetableCards.Add(resh);
        resh.ActionIndex[(int)MainPhaseAction.MainAction.SetSpell] = 0;
        f.Duel.MainPhase = menu;
        return f.AI.OnSelectIdleCmd(menu).Action == MainPhaseAction.MainAction.SetSpell;
    }

    private static void ResolveTriangle(Fixture f, ClientCard triangle)
    {
        f.Chain(triangle, true, 2);
        f.Executor.OnChainSolved(1);
        f.EndChain();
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
        f.Chain(lev, true, 1);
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
        Is(f.Select(HintMsg.SpSummon, squamata, tohushaddoll), Squamata,
            "Ariel did not recover the banished Squamata");
        f.Move(squamata, CardLocation.MonsterZone);
        squamata.Position = (int)f.Executor.OnSelectPosition(Squamata,
            new[] { CardPosition.FaceUpDefence, CardPosition.FaceDownDefence });
        f.EndChain();

        // Reverse the offer order so the scheduler must choose the recorded set.
        MainPhase menu = new MainPhase { CanEndPhase = true };
        menu.SpellSetableCards.Add(schism);
        menu.SpellSetableCards.Add(elFusion);
        schism.ActionIndex[(int)MainPhaseAction.MainAction.SetSpell] = 0;
        elFusion.ActionIndex[(int)MainPhaseAction.MainAction.SetSpell] = 1;
        f.Duel.MainPhase = menu;
        MainPhaseAction first = f.AI.OnSelectIdleCmd(menu);
        Require(first.Action == MainPhaseAction.MainAction.SetSpell && first.Index == 1,
            "Expected El Shaddoll Fusion before Schism");
        f.Move(elFusion, CardLocation.SpellZone, true);
        menu = new MainPhase { CanEndPhase = true };
        menu.SpellSetableCards.Add(schism);
        f.Duel.MainPhase = menu;
        MainPhaseAction second = f.AI.OnSelectIdleCmd(menu);
        Require(second.Action == MainPhaseAction.MainAction.SetSpell && second.Index == 0,
            "Expected Schism when it is the only offered set");
        f.Move(schism, CardLocation.SpellZone, true);

        LevComboEvidence["levPlusCost"] = Snapshot(f, 3, 2, 1,
            "Control endboard: Wendikuruhu, Ariel and face-down Squamata; Lev remains face-up, while El Shaddoll Fusion and Schism are set. The face-down Flip body makes Wendikuruhu's position-change interaction legal instead of merely displayed on the board.");
        return f;
    }

    private static Fixture RemovedKnightOpening()
    {
        var f = new Fixture();
        var knight = f.Add(Armageddon, CardLocation.Hand);
        var main = new MainPhase { CanEndPhase = true };
        main.SummonableCards.Add(knight);
        f.Duel.MainPhase = main;
        Require(f.AI.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Summon, "Did not summon Knight");
        f.Move(knight, CardLocation.MonsterZone);
        f.Chain(knight, false);
        f.Move(knight, CardLocation.Grave);
        f.Duel.SolvingChainIndex = 1;
        f.Move(Card(Squamata, CardLocation.Deck), CardLocation.Grave);
        f.EndChain();
        f.Add(Wendi, CardLocation.Grave);
        f.Add(Grysta, CardLocation.MonsterZone, 0, true);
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

        Run("Lev takes Construct over a stranded Wendikuruhu", () =>
        {
            Fixture f = new Fixture();
            f.Add(Hedgehog, CardLocation.MonsterZone);
            f.Add(Dragon, CardLocation.Hand);
            SetPrivate(f.Executor, "_normalSpent", true);
            f.Chain(f.Add(Lev, CardLocation.SpellZone), true, 1);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Wendikuruhu), f.Extra(Construct)),
                Construct, "Face-up Hedgehog was mistaken for a usable Flip");
        });

        Run("Lev can still use an existing face-down Flip", () =>
        {
            Fixture f = new Fixture();
            f.Add(Hedgehog, CardLocation.MonsterZone, 0, true);
            SetPrivate(f.Executor, "_normalSpent", true);
            f.Chain(f.Add(Lev, CardLocation.SpellZone), true, 1);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Construct), f.Extra(Wendikuruhu)),
                Wendikuruhu, "Lev missed a live Flip interruption");
        });

        Run("Apkallone discards Wendi to repair the board after a face-up revival", () =>
        {
            Fixture f = new Fixture();
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Hedgehog, CardLocation.MonsterZone);
            ClientCard purulia = f.Add(Purulia, CardLocation.Hand);
            ClientCard wendi = f.Add(Wendi, CardLocation.Hand);
            ClientCard schism = f.Add(Schism, CardLocation.Hand);
            f.Chain(f.Add(Apkallone, CardLocation.Grave), true, 1);
            Is(f.Select(HintMsg.Discard, purulia, schism, wendi), Wendi,
                "Apkallone kept Wendi without a face-down Flip");
        });

        Run("Apkallone keeps Wendi when the face-down Flip is already in place", () =>
        {
            Fixture f = new Fixture();
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Hedgehog, CardLocation.MonsterZone, 0, true);
            ClientCard purulia = f.Add(Purulia, CardLocation.Hand);
            ClientCard wendi = f.Add(Wendi, CardLocation.Hand);
            f.Chain(f.Add(Apkallone, CardLocation.Grave), true, 1);
            Is(f.Select(HintMsg.Discard, wendi, purulia), Purulia,
                "Spent Wendi when the flip was already available");
        });

        Run("Apkallone cannot use Wendi twice to set a Flip", () =>
        {
            Fixture f = new Fixture();
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            ClientCard wendi = f.Add(Wendi, CardLocation.Grave);
            Require(f.AI.OnSelectEffectYn(wendi, Desc(Wendi, 1)), "Initial Wendi was unavailable");
            f.Move(wendi, CardLocation.Hand);
            ClientCard purulia = f.Add(Purulia, CardLocation.Hand);
            f.Chain(f.Add(Apkallone, CardLocation.Grave), true, 1);
            Is(f.Select(HintMsg.Discard, wendi, purulia), Purulia,
                "Valued an already spent Wendi as a second set");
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

            Require((bool)typeof(Shaddoll2025Executor)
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

        Run("A missing Mesh search cannot block a legal Lev tribute in the current menu", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.SpellZone);
            f.Add(Mesh, CardLocation.MonsterZone);
            f.Add(Wendi, CardLocation.Hand);
            ClientCard fusion = f.Add(ElFusion, CardLocation.Hand);
            Is(f.SelectIdle(Offer(fusion, 0), Offer(lev, 1)), Lev,
                "A projected Mesh search vetoed the available Construct continuation");
        });

        Run("A negated Mesh search continues from the held Wendi and Void instead of projecting a search result", () =>
        {
            Fixture f = new Fixture();
            f.Add(Lev, CardLocation.SpellZone);
            ClientCard mesh = f.Add(Mesh, CardLocation.MonsterZone);
            ClientCard voidCard = f.Add(Void, CardLocation.Hand);
            ClientCard wendi = f.Add(Wendi, CardLocation.Hand);
            f.Add(Droll, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(mesh, Desc(Mesh, 1)), "Mesh search was not tried");
            f.Chain(mesh, true, 1);
            f.Duel.NegatedChainIndexList.Add(1);
            f.EndChain();
            Is(f.SelectIdle(Offer(voidCard, 0)), Void, "The resolved negate left an artificial wait for the Mesh search");
            f.Move(voidCard, CardLocation.SpellZone);
            f.Chain(voidCard, true);
            Is(f.Select(HintMsg.Confirm, wendi), Wendi, "Recovery lost the Wendi that was already in hand");
        });

        Run("A negated Lev dump releases recovery with the real hand and retains its Extra Deck lock", () =>
        {
            Fixture f = new Fixture();
            ClientCard lev = f.Add(Lev, CardLocation.Hand);
            ClientCard fusion = f.Add(Fusion, CardLocation.Hand);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(Squamata, CardLocation.Hand);
            Is(f.SelectIdle(Offer(lev, 0), Offer(fusion, 0)), Lev, "The guided route did not open with Lev");
            f.Move(lev, CardLocation.SpellZone);
            f.Chain(lev, true);
            f.Duel.NegatedChainIndexList.Add(1);
            f.Move(lev, CardLocation.Grave);
            f.EndChain();
            Is(f.SelectIdle(Offer(fusion, 0)), Fusion, "A spent Lev still blocked the Fusion recovery");
            Require((bool)typeof(Shaddoll2025Executor).GetField("_shaddollExtraDeckLock", Flags).GetValue(f.Executor),
                "Recovery incorrectly removed Lev's paid Extra Deck lock");
            Require(f.Bot.HasInExtra(Apkallone), "Recovery assumed the negated dump put Apkallone in the GY");
        });

        Run("Opening Fusion replans from the current menu and retires its projected trigger picks on negate", () =>
        {
            Fixture f = new Fixture();
            f.Add(Fusion, CardLocation.Hand);
            ClientCard quick = f.Add(ElFusion, CardLocation.Hand);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(Squamata, CardLocation.Hand);
            Is(f.SelectIdle(Offer(quick, 0)), ElFusion, "The planner selected a starter absent from the menu");
            f.Move(quick, CardLocation.SpellZone);
            f.Chain(quick, true);
            f.Duel.NegatedChainIndexList.Add(1);
            f.Move(quick, CardLocation.Grave);
            f.EndChain();
            Require(typeof(Shaddoll2025Executor).GetField("_openingCommit", Flags).GetValue(f.Executor) == null,
                "The next chain inherited trigger picks from a Fusion that never summoned");
            Require(f.Bot.HasInHand(Wendi) && f.Bot.HasInHand(Squamata), "Negated Fusion spent its projected materials");
        });

        Run("A successful opening Fusion keeps its trigger choice attached to the observed material", () =>
        {
            Fixture f = new Fixture();
            ClientCard fusion = f.Add(Fusion, CardLocation.Hand);
            ClientCard wendi = f.Add(Wendi, CardLocation.Hand);
            ClientCard squamata = f.Add(Squamata, CardLocation.Hand);
            Is(f.SelectIdle(Offer(fusion, 0)), Fusion, "No opening Fusion was committed");
            f.Move(fusion, CardLocation.SpellZone);
            f.Chain(fusion, true);
            ClientCard wendik = f.Extra(Wendikuruhu);
            Is(f.Select(HintMsg.SpSummon, wendik, f.Extra(Winda)), Wendikuruhu, "The prepared Fusion target changed");
            f.Move(wendi, CardLocation.Grave);
            f.Move(squamata, CardLocation.Grave);
            f.Move(wendik, CardLocation.MonsterZone);
            f.EndChain();
            f.Chain(wendi, true, 1);
            var sources = (HashSet<ClientCard>)typeof(Shaddoll2025Executor)
                .GetField("_openingTriggerSources", Flags).GetValue(f.Executor);
            Require(sources.Contains(wendi), "The confirmed material lost its planned trigger options");
            f.Duel.NegatedChainIndexList.Add(1);
            f.EndChain();
            Require(sources.Count == 0, "A negated material trigger left dependent choices armed");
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

        Run("Use an offered Lev before Knight to preserve the Normal Set for Ariel", () =>
        {
            Fixture f = new Fixture();
            var knight = f.Add(Armageddon, CardLocation.Hand);
            var lev = f.Add(Lev, CardLocation.Hand);
            f.Add(Ariel, CardLocation.Hand);
            var main = new MainPhase { CanEndPhase = true };
            main.SummonableCards.Add(knight);
            main.ActivableCards.Add(lev);
            main.ActivableDescs.Add(0);
            lev.ActionActivateIndex[0] = 0;
            f.Duel.MainPhase = main;
            Require(f.AI.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate,
                "Knight unnecessarily consumed the Normal Set");
        });

        Run("When Knight is offered, keep the guaranteed send before milling", () =>
        {
            Fixture f = new Fixture();
            var knight = f.Add(Armageddon, CardLocation.Hand);
            var scheiren = f.Add(Scheiren, CardLocation.Hand);
            f.Add(Beast, CardLocation.Hand);
            var main = new MainPhase { CanEndPhase = true };
            main.SummonableCards.Add(knight);
            main.ActivableCards.Add(scheiren);
            main.ActivableDescs.Add(Desc(Scheiren, 0));
            scheiren.ActionActivateIndex[Desc(Scheiren, 0)] = 0;
            f.Duel.MainPhase = main;
            Require(f.AI.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Summon,
                "Scheiren displaced the offered Knight starter");
        });

        Run("An interrupted Void route keeps Mesh through the open Quick Effect window", () =>
        {
            var f = new Fixture();
            var used = (HashSet<int>)typeof(Shaddoll2025Executor).GetField("_usedEffects", Flags).GetValue(f.Executor);
            used.UnionWith(new[] { Void, Squamata, Grysta });
            f.Add(Void, CardLocation.Grave);
            f.Add(Armageddon, CardLocation.Removed);
            f.Add(Squamata, CardLocation.Removed);
            f.Add(Grysta, CardLocation.Removed);
            var mesh = f.Add(Mesh, CardLocation.MonsterZone);
            f.Add(Squamata, CardLocation.Hand);
            f.Add(42141493, CardLocation.Hand);
            var quick = f.Add(Faimena, CardLocation.Hand);
            int pick = f.AI.OnSelectChain(new[] { quick }, new[] { Desc(Faimena, 0) }, new[] { false });
            Require(pick == -1, "Consumed Mesh before its ignition window");
            Is(f.SelectIdle(Offer(quick, 0), Offer(mesh, 1)), Mesh, "Skipped the actual Mesh search");
        });

        Run("A spare Shaddoll stays in hand when its Flip is already set", () =>
        {
            foreach (int id in new[] { Squamata, Dragon, Hedgehog })
            {
                var f = new Fixture();
                f.Add(Wendikuruhu, CardLocation.MonsterZone);
                f.Add(Ariel, CardLocation.MonsterZone);
                f.Add(Beast, CardLocation.MonsterZone, 0, true);
                f.Add(id, CardLocation.MonsterZone, 0, true);
                var main = new MainPhase { CanEndPhase = true };
                main.MonsterSetableCards.Add(f.Add(id, CardLocation.Hand));
                f.Duel.MainPhase = main;
                Require(f.AI.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.SetMonster,
                    "Filled the last main zone with a duplicate " + id);
            }
        });

        Run("Faimena has no future Apkallone target on a blank board", () =>
        {
            var f = new Fixture();
            f.Add(Mesh, CardLocation.MonsterZone);
            f.Add(Squamata, CardLocation.Hand);
            f.Chain(f.Add(Faimena, CardLocation.Grave), true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Apkallone), f.Extra(Winda)), Winda,
                "Spent a Fusion on an empty negate");
        });

        Run("Schism locks an incoming field summon before a delayed negate", () =>
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendi, CardLocation.Grave);
            f.Add(Hedgehog, CardLocation.Grave);
            var trap = f.Add(Schism, CardLocation.SpellZone, 0, true);
            var engine = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            WithText(engine, "Once per turn: You can Special Summon 1 monster from your Deck.");
            f.Chain(engine, false);
            Require(f.AI.OnSelectEffectYn(trap, 0), "No lock before the first field summon");
            f.Duel.CurrentChain.Add(trap);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(trap, 0, 0));
            f.Duel.SolvingChainIndex = 2;
            Is(f.Select(HintMsg.SpSummon, f.Extra(Apkallone), f.Extra(Winda)), Winda,
                "A delayed on-summon trigger cannot negate the lower link");
        });

        Run("El Fusion locks before extension even when the Flip engine is live", () =>
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone, 0, true);
            f.Add(Squamata, CardLocation.MonsterZone);
            f.Add(Beast, CardLocation.MonsterZone);
            f.Add(Grysta, CardLocation.Hand);
            f.Add(Scheiren, CardLocation.Hand);
            f.Add(Schism, CardLocation.SpellZone, 0, true);
            f.Add(18377261, CardLocation.MonsterZone, 1);
            f.Add(Hedgehog, CardLocation.Grave);
            f.Add(Wendi, CardLocation.Grave);
            f.Duel.LastSummonPlayer = 1;
            f.Executor.OnSpSummoned();
            var quick = f.Add(Faimena, CardLocation.Hand);
            var fusion = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
            // Schism is set but absent from the legal offer after a trap lock.
            int pick = f.AI.OnSelectChain(new[] { quick, fusion },
                new[] { Desc(Faimena, 0), 0 }, new[] { false, false });
            Require(pick == 1, "Failed to use the offered Quick-Play when Schism was unavailable");
            fusion.Position = (int)CardPosition.FaceUpAttack;
            f.Chain(fusion, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Mesh), f.Extra(Shekhinaga),
                f.Extra(19261966), f.Extra(Apkallone), f.Extra(Winda)), Winda,
                "Valued conditional protection over the live lock");
        });

        Run("Keep Mesh for the Lev search before using Faimena", () =>
        {
            Fixture f = new Fixture();
            f.Add(Mesh, CardLocation.MonsterZone);
            f.Add(Scheiren, CardLocation.Hand);
            f.Add(Ash, CardLocation.Hand);
            var faimena = f.Add(Faimena, CardLocation.Hand);
            Require(!f.AI.OnSelectEffectYn(faimena, Desc(Faimena, 0)),
                "Faimena spent Mesh before it could search Lev");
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

            f.Chain(mesh, true, 1);
            Is(f.Select(HintMsg.AddToHand, Card(Lev, CardLocation.Deck),
                Card(Schism, CardLocation.Deck), Card(ElFusion, CardLocation.Deck)), Lev,
                "Meshachrer did not search Lev for the recorded Armageddon route");
            ClientCard lev = f.Add(Lev, CardLocation.Hand);
            f.Executor.OnMove(lev, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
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

        Run("Schism locks before the first summon even when a spare WIND offers a Flip engine", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Duel.Turn = 2;
            ClientCard scheiren = f.Add(Scheiren, CardLocation.MonsterZone);
            ClientCard setWendi = f.Add(Wendi, CardLocation.MonsterZone, 0, true);
            ClientCard hedge = f.Add(Hedgehog, CardLocation.Grave);
            f.Add(Droll, CardLocation.Grave);
            f.Add(Ash, CardLocation.Grave);
            f.Add(Purulia, CardLocation.Grave);
            f.Add(Void, CardLocation.Grave);
            f.Add(Resh, CardLocation.SpellZone, 0, true);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone);
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Apkallone), f.Extra(Wendikuruhu), f.Extra(Winda)),
                Winda, "Idle Flip setup displaced the pre-summon lock");
            ClientCard first = f.Select(HintMsg.FusionMaterial, scheiren, setWendi, hedge);
            Require(first == scheiren || first == hedge, "Schism spent the set Flip");
            Is(f.Select(HintMsg.FusionMaterial, first == hedge ? scheiren : hedge, setWendi),
                first == hedge ? Scheiren : Hedgehog, "Schism lost the planned DARK pair");
        });

        Run("Scheiren leaves the exact target of a lower Wendikuruhu link in the grave", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            ClientCard wendi = f.Add(Wendi, CardLocation.Grave);
            ClientCard fusion = f.Add(Wendikuruhu, CardLocation.Grave);
            ClientCard scheiren = f.Add(Scheiren, CardLocation.Grave);
            f.Chain(fusion, false, 1);
            f.Duel.CurrentChainInfo[0].Targets.Add(wendi);
            foreach (ClientCard link in new[] { wendi, scheiren })
            {
                f.Duel.CurrentChain.Add(link);
                f.Duel.CurrentChainInfo.Add(new ChainInfo(link, 0, Desc(link.Id, 1)));
            }
            f.Duel.SolvingChainIndex = 3;
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda)), Winda, "Expected the offered Winda");
            Is(f.Select(HintMsg.FusionMaterial, fusion, wendi), Wendikuruhu,
                "Scheiren shuffled away the pending recovery target");
        });

        Run("Wendi sets removal under board pressure instead of a delayed draw", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Duel.Turn = 2;
            f.Add(Winda, CardLocation.MonsterZone);
            f.Add(Resh, CardLocation.SpellZone, 0, true);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Add(CyberDragon, CardLocation.MonsterZone, 1);
            f.Chain(f.Add(Wendi, CardLocation.Grave), true, 1);
            Is(f.Select(HintMsg.SpSummon, Card(Beast, CardLocation.Deck), Card(Dragon, CardLocation.Deck),
                Card(Squamata, CardLocation.Deck)), Squamata, "Wendi ignored the opposing attackers");
        });

        Run("Scheiren can still use a pending recovery target when the pair is forced", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            ClientCard wendi = f.Add(Wendi, CardLocation.Grave);
            ClientCard fusion = f.Add(Wendikuruhu, CardLocation.Grave);
            ClientCard scheiren = f.Add(Scheiren, CardLocation.Grave);
            f.Chain(fusion, false, 1);
            f.Duel.CurrentChainInfo[0].Targets.Add(wendi);
            f.Duel.CurrentChain.Add(scheiren);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(scheiren, 0, Desc(Scheiren, 1)));
            f.Duel.SolvingChainIndex = 2;
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda)), Winda, "Expected Winda");
            Is(f.Select(HintMsg.FusionMaterial, wendi), Wendi, "Rejected the only offered material");
        });

        Run("Wendi prepares a bounce for a live Extra Deck threat", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Duel.Turn = 2;
            f.Add(Winda, CardLocation.MonsterZone);
            f.Add(HopeHarbinger, CardLocation.MonsterZone, 1).IsSpecialSummoned = true;
            f.Add(CyberDragon, CardLocation.MonsterZone, 1);
            f.Chain(f.Add(Wendi, CardLocation.Grave), true, 1);
            Is(f.Select(HintMsg.SpSummon, Card(Beast, CardLocation.Deck), Card(Dragon, CardLocation.Deck),
                Card(Squamata, CardLocation.Deck)), Dragon, "Missed the Extra Deck bounce");
        });

        Run("Wendi still sets Beast when there is no live removal target", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Chain(f.Add(Wendi, CardLocation.Grave), true, 1);
            Is(f.Select(HintMsg.SpSummon, Card(Beast, CardLocation.Deck), Card(Dragon, CardLocation.Deck),
                Card(Squamata, CardLocation.Deck)), Beast, "Quiet board lost the draw");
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

        Run("Prepared Schism chains Winda to a first hand summon or token spell", () =>
        {
            foreach (string scenario in new[] { "original", "with Grysta", "token spell" })
            {
                bool hand = scenario != "token spell";
                var f = new Fixture();
                f.Duel.Player = 1;
                f.Duel.Turn = 2;
                f.AI.OnNewTurn();
                var el = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
                f.Add(Lev, CardLocation.SpellZone);
                var trap = f.Add(Schism, CardLocation.SpellZone, 0, true);
                var flip = f.Add(Wendikuruhu, CardLocation.MonsterZone);
                f.Add(Ariel, CardLocation.MonsterZone);
                f.Add(Squamata, CardLocation.MonsterZone, 0, true);
                f.Add(scenario == "original" ? Squamata : Grysta, CardLocation.MonsterZone, 0, true);
                f.Add(Dragon, CardLocation.Hand);
                f.Add(Cartesia, CardLocation.Hand);
                var dark = f.Add(Hedgehog, CardLocation.Grave);
                var wind = f.Add(Wendi, CardLocation.Grave);
                var light = f.Add(Construct, CardLocation.Grave);
                f.Add(Mesh, CardLocation.Grave);
                var starter = hand ? f.Add(4881365, CardLocation.Hand, 1) :
                    f.Add(TradeIn, CardLocation.SpellZone, 1);
                if (!hand)
                {
                    WithText(starter, "Special Summon up to 4 Tokens in Defense Position.");
                    f.Duel.LastSummonPlayer = 1;
                    f.Executor.OnSpSummoned();
                }
                f.Chain(starter, false);
                int index = f.AI.OnSelectChain(new[] { el, trap, flip },
                    new[] { 0, 0, Desc(Wendikuruhu, 0) }, new[] { false, false, false });
                Require(index == 1, "Passed Schism on " + (hand ? "hand summon" : "token spell"));
                trap.Position = (int)CardPosition.FaceUpAttack;
                f.Duel.CurrentChain.Add(trap);
                f.Duel.CurrentChainInfo.Add(new ChainInfo(trap, 0, 0));
                f.Duel.LastChainPlayer = 0;
                Require(f.AI.OnSelectEffectYn(trap, 0), "Declined Fusion on confirmation");
                f.Duel.SolvingChainIndex = 2;
                Is(f.Select(HintMsg.SpSummon, f.Extra(Apkallone), f.Extra(Winda), f.Extra(Construct)),
                    Winda, "Missed Winda before resolution");
                var group = f.Select(HintMsg.FusionMaterial, 2, 2, dark, wind, light);
                Require(group.Contains(dark), "Missing DARK material");
                Require(scenario == "original" || !group.Contains(wind), "Spent the last Grysta copy effect");
            }
        });

        Run("Ariel revives a different Flip when Squamata is already set", () =>
        {
            var f = new Fixture();
            f.Add(Lev, CardLocation.SpellZone);
            var wind = f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Chain(f.Add(ElFusion, CardLocation.SpellZone), true);
            f.Executor.OnMove(wind, 0, (int)CardLocation.Extra, 0, (int)CardLocation.MonsterZone);
            f.Add(Hedgehog, CardLocation.Grave);
            f.Add(Wendi, CardLocation.Grave);
            f.Add(Squamata, CardLocation.MonsterZone, 0, true);
            f.Chain(f.Add(Ariel, CardLocation.MonsterZone), true);
            Is(f.Select(HintMsg.SpSummon, f.Add(Squamata, CardLocation.Removed),
                f.Add(Grysta, CardLocation.Removed)), Grysta, "Duplicated a prepared Squamata");
        });

        Run("Wendikuruhu leaves a duplicate once-per-turn Flip set", () =>
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            var wind = f.Add(Wendikuruhu, CardLocation.MonsterZone);
            var a = f.Add(Squamata, CardLocation.MonsterZone, 0, true);
            var b = f.Add(Squamata, CardLocation.MonsterZone, 0, true);
            f.Add(Ariel, CardLocation.MonsterZone);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Chain(wind, true);
            Require(f.Select(HintMsg.PosChange, 1, 2, a, b).Count == 1, "Exposed two copies for one effect");
            Require(f.Select(HintMsg.PosChange, 2, 2, a, b).Count == 2, "Ignored mandatory minimum");
        });

        Run("Prepared Flip shell establishes Winda before the first Special Summon", () =>
        {
            Fixture f = ExecuteLevOpening();
            f.Duel.Turn = 2;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            ClientCard schism = f.Bot.GetSpells().Single(c => c.IsCode(Schism));
            ClientCard flipFuel = f.Bot.GetMonsters().Single(c => c.IsCode(Squamata));
            ClientCard hedgehog = f.Bot.Graveyard.Single(c => c.IsCode(Hedgehog));
            ClientCard wendi = f.Bot.Graveyard.Single(c => c.IsCode(Wendi));
            Require(f.AI.OnSelectEffectYn(schism, 0),
                "Protected Schism waited until Winda could no longer count the first summon");
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda), f.Extra(Apkallone),
                f.Extra(Construct)), Winda,
                "Protected pre-summon Schism failed to establish the summon limit");
            IList<ClientCard> materials = f.Select(HintMsg.FusionMaterial, 2, 2, hedgehog, wendi, flipFuel);
            Require(!materials.Contains(flipFuel), "Schism consumed the only prepared Wendikuruhu Flip fuel");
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

        Run("A spent Lev does not prevent Dragon from answering Ripper behind Winda", () =>
        {
            Fixture f = new Fixture();
            f.Add(Lev, CardLocation.SpellZone);
            f.Add(Winda, CardLocation.MonsterZone);
            var ripper = f.Add(Ripper, CardLocation.MonsterZone, 1);
            ripper.IsSpecialSummoned = true;
            var dragon = f.Add(Dragon, CardLocation.Hand);
            var main = new MainPhase { CanEndPhase = true };
            main.MonsterSetableCards.Add(dragon);
            f.Duel.MainPhase = main;
            Require(f.AI.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SetMonster,
                "An unavailable Lev effect blocked the removal set");
            f.Move(dragon, CardLocation.MonsterZone, true);
            f.Duel.Turn = 3;
            f.AI.OnNewTurn();
            main = new MainPhase { CanEndPhase = true };
            main.ReposableCards.Add(dragon);
            f.Duel.MainPhase = main;
            Require(f.AI.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Repos,
                "Dragon never flipped against the larger monster");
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
            f.Duel.Player = 1;
            ClientCard wendik = f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Squamata, CardLocation.MonsterZone, 0, true);
            ClientCard own = Card(Wendi, CardLocation.MonsterZone);
            own.Controller = 0;
            ClientCard enemy = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            enemy.IsSpecialSummoned = true;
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
            f.Add(BlueEyesAlternative, CardLocation.MonsterZone, 1).IsSpecialSummoned = true;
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

            f.Add(BlueEyesAlternative, CardLocation.MonsterZone, 1).IsSpecialSummoned = true;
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

        Run("Reserve Mesh when Void sends Scheiren during the Lev route", () =>
        {
            var f = new Fixture();
            f.Add(Lev, CardLocation.SpellZone);
            f.Add(Mesh, CardLocation.MonsterZone);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(ElFusion, CardLocation.Hand);
            f.Add(Schism, CardLocation.Hand);
            var scheiren = f.Add(Scheiren, CardLocation.Grave);
            Require(!f.AI.OnSelectEffectYn(scheiren, Desc(Scheiren, 1)), "Scheiren locked out the tribute");
        });
        Run("Without a live Lev later on Scheiren can recover into Winda", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 3;
            f.Add(Mesh, CardLocation.MonsterZone);
            var scheiren = f.Add(Scheiren, CardLocation.Grave);
            Require(f.AI.OnSelectEffectYn(scheiren, Desc(Scheiren, 1)), "Suppressed recovery without a live Lev");
        });
        Run("Wendikuruhu enters in attack before Uzuhime can attack three times", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 2;
            f.Bot.LifePoints = 7200;
            var enemy = f.Add(57566760, CardLocation.MonsterZone, 1);
            enemy.Overlays.Add(0);
            enemy.Overlays.Add(0);
            var positions = new[] { CardPosition.FaceUpDefence, CardPosition.FaceUpAttack };
            Require(f.Executor.OnSelectPosition(Wendikuruhu, positions) == CardPosition.FaceUpAttack,
                "Exposed 2800 DEF on summon");
            Require(f.Executor.OnSelectPosition(Wendikuruhu, new[] { CardPosition.FaceUpDefence }) ==
                CardPosition.FaceUpDefence, "Used an unavailable position");
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            enemy.Overlays.Clear();
            Require(f.Executor.OnSelectPosition(Wendikuruhu, positions) == CardPosition.FaceUpDefence,
                "Counted detached materials as extra attacks");
        });
        Run("Double-Edged Sword doubles the reflection risk on our own body", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 4;
            var body = f.Add(Granguignol, CardLocation.MonsterZone);
            Set(body, "Attack", 4500);
            f.Add(41927278, CardLocation.SpellZone, 1).SetEquipTarget(body);
            f.Add(57566760, CardLocation.MonsterZone, 1);
            var main = new MainPhase { CanEndPhase = true };
            main.ReposableCards.Add(body);
            f.Duel.MainPhase = main;
            f.Bot.LifePoints = 8000;
            Require(f.AI.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Repos, "Left 9000 damage exposed");
        });
        Run("El Fusion escapes repeat reflection even with a live Flip engine", () =>
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            f.Duel.Turn = 3;
            f.Bot.LifePoints = 7200;
            var enemy = f.Add(57566760, CardLocation.MonsterZone, 1);
            enemy.Overlays.Add(0);
            enemy.Overlays.Add(0);
            var body = f.Add(Wendikuruhu, CardLocation.MonsterZone);
            body.Position = (int)CardPosition.FaceUpDefence;
            var dark = f.Add(Squamata, CardLocation.MonsterZone);
            dark.Position = (int)CardPosition.FaceUpDefence;
            var fuel = f.Add(Grysta, CardLocation.MonsterZone, 0, true);
            var quick = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
            Require(f.AI.OnSelectEffectYn(quick, Desc(ElFusion, 0)), "Held El Fusion through 8400 damage");
            f.Chain(quick, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Apkallone), f.Extra(Winda)), Winda, "Missed defensive Winda");
            var group = f.Select(HintMsg.FusionMaterial, 2, 2, fuel, dark, body);
            Require(group.Contains(body) && group.Contains(dark), "Left the lethal reflector target");
            Require(f.Executor.OnSelectPosition(Winda, new[] { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence }) ==
                CardPosition.FaceUpDefence, "Exposed the higher Winda stat");
        });
        Run("Rank V leaves room for one more attacker and keeps the hand traps", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 23;
            f.Bot.LifePoints = 3000;
            var attacker = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Set(attacker, "Attack", 2600);
            var main = new MainPhase { CanEndPhase = true };
            foreach (int id in new[] { Ash, Cartesia, Cartesia, Veiler, 42141493 })
            {
                var card = f.Add(id, CardLocation.Hand);
                card.ActionIndex[(int)MainPhaseAction.MainAction.SetMonster] = main.MonsterSetableCards.Count;
                main.MonsterSetableCards.Add(card);
            }
            f.Duel.MainPhase = main;
            var action = f.AI.OnSelectIdleCmd(main);
            Require(action.Action == MainPhaseAction.MainAction.SetMonster && (action.Index == 1 || action.Index == 2),
                "Failed to spend a duplicate Cartesia at 400 LP margin");
        });
        Run("A spare Veiler can block a large attacker while keeping one response", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 6;
            f.Bot.LifePoints = 7200;
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            var main = new MainPhase { CanEndPhase = true };
            main.MonsterSetableCards.Add(f.Add(Veiler, CardLocation.Hand));
            main.MonsterSetableCards.Add(f.Add(Veiler, CardLocation.Hand));
            f.Duel.MainPhase = main;
            Require(f.AI.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SetMonster, "Kept both Veilers");
        });
        Run("Apkallone prepares Faimena before a second opposing summon", () =>
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            f.Duel.Turn = 2;
            f.Add(Granguignol, CardLocation.MonsterZone);
            var diviner = f.Add(92919429, CardLocation.MonsterZone, 1);
            var faimena = f.Add(Faimena, CardLocation.Hand);
            var spare = f.Add(42141493, CardLocation.Hand);
            var apk = f.Add(Apkallone, CardLocation.Grave);
            f.Chain(apk, true, 1);
            var wendi = Card(Wendi, CardLocation.Deck);
            Is(f.Select(HintMsg.AddToHand, Card(Schism, CardLocation.Deck), wendi,
                Card(Squamata, CardLocation.Deck)), Wendi, "Searched a trap during the opposing Main Phase");
            f.Move(wendi, CardLocation.Hand);
            Is(f.Select(HintMsg.Discard, spare, faimena, wendi), Wendi, "Discard did not establish material");
            f.Move(wendi, CardLocation.Grave);
            f.EndChain();
            Require(f.AI.OnSelectEffectYn(wendi, Desc(Wendi, 1)), "Refused the Wendi set");
            f.Chain(wendi, true, 1);
            var squamata = Card(Squamata, CardLocation.Deck);
            Is(f.Select(HintMsg.SpSummon, Card(Grysta, CardLocation.Deck), squamata),
                Squamata, "Did not set a DARK Flip");
            f.Move(squamata, CardLocation.MonsterZone, true);
            f.EndChain();
            f.Enemy.MonsterZone[diviner.Sequence] = null;
            var sanaki = f.Add(11161666, CardLocation.MonsterZone, 1);
            sanaki.IsSpecialSummoned = true;
            f.Chain(sanaki, false);
            var knight = f.Add(Armageddon, CardLocation.Hand);
            Require(f.AI.OnSelectEffectYn(faimena, Desc(Faimena, 0)), "Did not use the newly drawn DARK");
            f.Move(faimena, CardLocation.Grave);
            f.Chain(faimena, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda)), Winda, "Missed Winda");
            var group = f.Select(HintMsg.FusionMaterial, 2, 2, knight, squamata);
            Require(group.Contains(knight) && group.Contains(squamata), "Lost the two legal materials");
        });
        Run("Construct respects destruction protection on an equipped reflector", () =>
        {
            var f = new Fixture();
            f.Bot.LifePoints = 1000;
            var construct = f.Add(Construct, CardLocation.MonsterZone);
            var reflector = f.Add(6327734, CardLocation.MonsterZone, 1);
            reflector.IsSpecialSummoned = true;
            var equip = f.Add(57736667, CardLocation.SpellZone, 1);
            equip.SetEquipTarget(reflector);
            Require(!f.Executor.OnPreBattleBetween(construct, reflector), "Construct attacked through Mayowashidori");
            equip.SetEquipTarget(null);
            Require(f.Executor.OnPreBattleBetween(construct, reflector), "Construct lost its unprotected removal");
        });
        Run("Wendikuruhu leaves lethal reflection without exposing a worse attack", () =>
        {
            var f = new Fixture();
            f.Bot.LifePoints = 2800;
            f.Duel.Turn = 4;
            var body = f.Add(Wendikuruhu, CardLocation.MonsterZone);
            body.Position = (int)CardPosition.FaceUpDefence;
            var reflector = f.Add(6327734, CardLocation.MonsterZone, 1);
            f.Add(57736667, CardLocation.SpellZone, 1).SetEquipTarget(reflector);
            var main = new MainPhase { CanEndPhase = true };
            main.ReposableCards.Add(body);
            f.Duel.MainPhase = main;
            Require(f.AI.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Repos, "Left 2800 DEF exposed");
            body.Position = (int)CardPosition.FaceUpAttack;
            Require(f.AI.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.Repos, "Switched back to lethal DEF");
        });
        Run("Spend a low ATK blocker against lethal battle burn", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 8;
            f.Bot.LifePoints = 2000;
            f.Add(5821478, CardLocation.MonsterZone, 1);
            var main = new MainPhase { CanEndPhase = true };
            main.MonsterSetableCards.Add(f.Add(42141493, CardLocation.Hand));
            var droll = f.Add(Droll, CardLocation.Hand);
            droll.ActionIndex[(int)MainPhaseAction.MainAction.SetMonster] = 1;
            main.MonsterSetableCards.Add(droll);
            f.Duel.MainPhase = main;
            var action = f.AI.OnSelectIdleCmd(main);
            Require(action.Action == MainPhaseAction.MainAction.SetMonster && action.Index == 1, "Passed or exposed burn damage");
        });
        Run("A hand trap stays in hand until visible damage threatens lethal", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 11;
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            var main = new MainPhase { CanEndPhase = true };
            main.MonsterSetableCards.Add(f.Add(Veiler, CardLocation.Hand));
            f.Duel.MainPhase = main;
            Require(f.AI.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.SetMonster, "Wasted Veiler early");
            f.Bot.LifePoints = 4900;
            Require(f.AI.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SetMonster, "Passed into 6000 damage");
        });
        Run("Scheiren uses a non-Shaddoll spare against lethal", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 8;
            f.Bot.LifePoints = 4600;
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Add(CyberDragon, CardLocation.MonsterZone, 1);
            f.Add(42141493, CardLocation.Hand);
            var scheiren = f.Add(Scheiren, CardLocation.Hand);
            Is(f.SelectIdle(Offer(scheiren, 0)), Scheiren, "Refused the only special summon");
        });
        Run("A removed Knight leaves hand Winda with the set Grysta intact", () =>
        {
            var f = RemovedKnightOpening();
            var set = f.Bot.GetMonsters().Single();
            var grysta = f.Add(Grysta, CardLocation.Hand);
            var knight = f.Add(Armageddon, CardLocation.Hand);
            f.Add(Veiler, CardLocation.Hand);
            var spell = f.Add(Fusion, CardLocation.Hand);
            Is(f.SelectIdle(Offer(spell, 0)), Fusion, "Held Fusion with live Winda");
            f.Chain(spell, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Construct), f.Extra(Winda)), Winda, "Missed hand Winda");
            var materials = f.Select(HintMsg.FusionMaterial, 2, 2, set, grysta, knight);
            Require(materials.Contains(grysta) && materials.Contains(knight), "Spent the set Grysta");
        });
        Run("After Knight is removed Maxx C permits Deployment on a lone set", () =>
        {
            var f = RemovedKnightOpening();
            SetPrivate(f.Executor, "_specialSummonsThisTurn", 1);
            ((IList<int>)typeof(DefaultExecutor).GetField("enemyResolvedEffectIdList", Flags).GetValue(f.Executor)).Add(MaxxC);
            f.Add(Faimena, CardLocation.Hand);
            var deployment = f.Add(6498706, CardLocation.Hand);
            Is(f.SelectIdle(Offer(deployment, 0)), deployment.Id, "Stopped on a lone set");
            var cartesia = f.Add(Cartesia, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(cartesia, Desc(Cartesia, 0)), "Deployment left Cartesia idle");
            f.Chain(cartesia, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Granguignol), f.Extra(Construct)), Construct, "Lost Construct after Deployment");
            var set = f.Bot.GetMonsters().First(c => c.IsFacedown());
            var materials = f.Select(HintMsg.FusionMaterial, 2, 2, set, cartesia, f.Bot.Hand.First(c => c.Id == Faimena));
            Require(materials.Contains(set) && materials.Contains(cartesia), "Chose the wrong Construct materials");
        });
        Run("Reserve the next draw before milling or drawing with Beast", () =>
        {
            var f = new Fixture();
            var beast = f.Add(Beast, CardLocation.Grave);
            var scheiren = f.Add(Scheiren, CardLocation.Hand);
            f.Add(Squamata, CardLocation.Hand);
            while (f.Bot.Deck.Count > 3) f.Bot.Deck.RemoveAt(0);
            Require(!f.AI.OnSelectEffectYn(scheiren, Desc(Scheiren, 0)), "Milled the remaining deck");
            while (f.Bot.Deck.Count > 1) f.Bot.Deck.RemoveAt(0);
            Require(!f.AI.OnSelectEffectYn(beast, Desc(Beast, 1)), "Drew the last card");
        });
        Run("Going second use the offered starter before passing into a set back row", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 2;
            f.Add(Schism, CardLocation.SpellZone, 1, true);
            var scheiren = f.Add(Scheiren, CardLocation.Hand);
            f.Add(Beast, CardLocation.Hand);
            f.Add(Squamata, CardLocation.Hand);
            f.Add(Ariel, CardLocation.Hand);
            var faimena = f.Add(Faimena, CardLocation.Hand);
            var starter = f.SelectIdle(Offer(scheiren, 0), Offer(faimena, 0));
            Require(starter == faimena || starter == scheiren, "Passed despite a live starter");
        });
        Run("Dragon remembers a confirmed set across chains and forgets shuffled sets", () =>
        {
            foreach (bool shuffle in new[] { false, true })
            {
                var f = new Fixture();
                var known = f.Add(ElFusion, CardLocation.SpellZone, 1, true);
                var other = f.Add(ElFusion, CardLocation.SpellZone, 1, true);
                other.SetId(0);
                f.AI.OnConfirmCard(known, ElFusion);
                f.EndChain();
                known.SetId(0);
                if (shuffle) f.AI.OnShuffleSetCard(known);
                var dragon = f.Add(Dragon, CardLocation.Grave);
                Require(f.AI.OnSelectEffectYn(dragon, Desc(Dragon, 1)), "Missed opposing sets");
                f.Chain(dragon, true, 1);
                var pick = f.Select(HintMsg.Destroy, known, other, f.Add(Lev, CardLocation.SpellZone),
                    f.Add(Schism, CardLocation.SpellZone, 0, true));
                Require(ReferenceEquals(pick, shuffle ? known : other), "Wrong use of a public reveal");
            }
        });
        Run("Schism rechecks occupied arrows before choosing a Fusion and sending", () =>
        {
            foreach (bool protectedNow in new[] { true, false })
            {
                var f = new Fixture();
                f.Duel.Player = 1;
                f.Duel.Turn = 3;
                f.Add(Squamata, CardLocation.Hand);
                f.Add(Fusion, CardLocation.Hand);
                f.Add(Apkallone, CardLocation.MonsterZone);
                var used = (HashSet<int>)typeof(Shaddoll2025Executor).GetField("_usedEffects", Flags).GetValue(f.Executor);
                used.Add(Apkallone + 1);
                foreach (int id in new[] { Winda, Purulia, Grysta, Squamata, Dragon, Hedgehog, Ariel, Wendi })
                    f.Add(id, CardLocation.Grave);
                var panther = f.Add(77482666, CardLocation.MonsterZone, 1);
                var link = f.Add(4063756, CardLocation.MonsterZone, 1);
                f.Enemy.MonsterZone[1] = null;
                f.Enemy.MonsterZone[5] = link;
                link.Sequence = 5;
                Set(link, "LinkMarker", 7);
                var schism = f.Add(Schism, CardLocation.SpellZone, 0, true);
                f.Duel.LastSummonPlayer = 1;
                f.Executor.OnSpSummoned();
                Require(f.AI.OnSelectEffectYn(schism, 0), "Declined Schism before the response");
                if (protectedNow)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        var token = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
                        Set(token, "Type", (int)(CardType.Monster | CardType.Token));
                        Set(token, "Attribute", (int)CardAttribute.Earth);
                        Set(token, "Attack", 0);
                        Set(token, "Defense", 0);
                    }
                    f.Add(4881365, CardLocation.MonsterZone, 1);
                    f.Executor.OnSpSummoned();
                    f.Executor.OnSpSummoned();
                }
                f.Chain(schism, true);
                var anoy = f.Extra(19261966);
                var fusion = f.Select(HintMsg.SpSummon, f.Extra(Mesh), f.Extra(Shekhinaga),
                    anoy, f.Extra(Apkallone), f.Extra(Winda));
                if (protectedNow)
                {
                    Is(fusion, Shekhinaga, "Missed a removal plus a payable negate");
                    Require(ReferenceEquals(f.Select(HintMsg.ToGrave, f.Enemy.MonsterZone[1], panther), panther),
                        "Sent a token instead of the live monster");
                }
                else
                {
                    Is(fusion, anoy.Id, "Skipped a live WATER send before the arrows filled");
                    Require(f.AI.OnSelectYesNo(Desc(Schism, 0)), "Ignored the unprotected WATER Link");
                    f.Add(BlueEyes, CardLocation.MonsterZone, 1);
                    Require(!f.AI.OnSelectYesNo(Desc(Schism, 0)), "Counted a send after the second arrow filled");
                }
            }
        });

        Run("Dragon interrupts face-up Destiny Board before unknown back row", () =>
        {
            var f = new Fixture();
            var dragon = f.Add(Dragon, CardLocation.Grave);
            var board = f.Add(94212438, CardLocation.SpellZone, 1);
            var other = f.Add(Schism, CardLocation.SpellZone, 1, true);
            Require(f.AI.OnSelectEffectYn(dragon, Desc(Dragon, 1)), "Declined the live win condition");
            f.Chain(dragon, true, 1);
            Is(f.Select(HintMsg.Destroy, other, board), board.Id, "Ignored Destiny Board");
        });
        Run("Apkallone follows unseen field use with blank text and identical copies", () =>
        {
            foreach (bool swap in new[] { false, true })
            {
                var f = new Fixture();
                var left = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
                var right = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
                WithText(left, string.Empty);
                WithText(right, string.Empty);
                var used = swap ? right : left;
                var unseen = swap ? left : right;
                f.Chain(used, true);
                f.Duel.NegatedChainIndexList.Add(1);
                f.Executor.OnChainSolved(1);
                f.EndChain();
                var apk = f.Add(Apkallone, CardLocation.MonsterZone);
                Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "No candidate with blank text");
                Require(ReferenceEquals(f.Select(HintMsg.Disable, left, right), unseen),
                    "Lost the activation when its resolution was negated");
            }
        });
        Run("An unknown activation is remembered at chain end without a solved callback", () =>
        {
            var f = new Fixture();
            var used = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            var other = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            WithText(used, string.Empty);
            WithText(other, string.Empty);
            f.Duel.CurrentChain.Add(used);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(used));
            f.Duel.NegatedChainIndexList.Add(1);
            f.EndChain();
            var apk = f.Add(Apkallone, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "No blank-text target");
            Require(ReferenceEquals(f.Select(HintMsg.Disable, used, other), other), "Lost the unknown activation");
        });
        Run("Field use expires on turn change, reset or leaving mid-chain", () =>
        {
            foreach (string reset in new[] { "turn", "flip", "leave" })
            {
                var f = new Fixture();
                var first = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
                var other = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
                WithText(first, string.Empty);
                WithText(other, string.Empty);
                f.Chain(first, true);
                if (reset == "leave")
                {
                    first.Location = CardLocation.Grave;
                    f.Executor.OnMove(first, 1, (int)CardLocation.MonsterZone, 1, (int)CardLocation.Grave);
                    first.Location = CardLocation.MonsterZone;
                    f.Executor.OnMove(first, 1, (int)CardLocation.Grave, 1, (int)CardLocation.MonsterZone);
                }
                f.Executor.OnChainSolved(1);
                if (reset == "flip")
                {
                    f.Executor.OnPosChange(first, (int)CardPosition.FaceUpAttack, (int)CardPosition.FaceDownDefence);
                    f.Executor.OnPosChange(first, (int)CardPosition.FaceDownDefence, (int)CardPosition.FaceUpAttack);
                }
                f.EndChain();
                if (reset == "turn")
                {
                    f.Duel.Turn++;
                    f.AI.OnNewTurn();
                }
                var apk = f.Add(Apkallone, CardLocation.MonsterZone);
                Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "No target after " + reset);
                Require(ReferenceEquals(f.Select(HintMsg.Disable, first, other), first), "History survived " + reset);
            }
        });
        Run("A hand effect that summons its user leaves field use unseen", () =>
        {
            var f = new Fixture();
            var arrived = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            var other = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            WithText(arrived, string.Empty);
            WithText(other, string.Empty);
            arrived.Location = CardLocation.Hand;
            f.Chain(arrived, true);
            arrived.Location = CardLocation.MonsterZone;
            f.Executor.OnChainSolved(1);
            f.EndChain();
            var apk = f.Add(Apkallone, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "No target");
            Require(ReferenceEquals(f.Select(HintMsg.Disable, arrived, other), arrived),
                "Hand activation penalized a new field body");
        });
        Run("Only the activated once-per-turn slot on this copy loses priority", () =>
        {
            foreach (int slot in new[] { 0, 1 })
            {
                var f = new Fixture();
                f.Duel.Player = 1;
                var engine = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
                var removal = f.Add(DarkMagician, CardLocation.MonsterZone, 1);
                WithText(engine, "Once per turn: You can Fusion Summon 1 Fusion Monster from your Extra Deck. " +
                    "Once per turn: You can draw 1 card.");
                WithText(removal, "Once per turn: You can destroy 1 card on the field.");
                f.Chain(engine, true, slot);
                f.Executor.OnChainSolved(1);
                f.EndChain();
                var apk = f.Add(Apkallone, CardLocation.MonsterZone);
                Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "No remaining threat");
                Require(ReferenceEquals(f.Select(HintMsg.Disable, engine, removal), slot == 0 ? removal : engine),
                    "Did not distinguish the two activated slots");
            }
        });
        Run("A fresh pending link still wins after an earlier activation on that copy", () =>
        {
            var f = new Fixture();
            var used = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            var other = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            WithText(used, string.Empty);
            WithText(other, string.Empty);
            f.Chain(used, true);
            f.Executor.OnChainSolved(1);
            f.EndChain();
            f.Chain(used, false, 1);
            var apk = f.Add(Apkallone, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "Missed a second effect");
            Require(ReferenceEquals(f.Select(HintMsg.Disable, other, used), used), "Ignored pending link");
        });

        Run("Swapping only effect text reverses Apkallone targeting on the same two IDs", () =>
        {
            foreach (bool swap in new[] { false, true })
            {
                var f = new Fixture();
                f.Duel.Player = 1;
                var left = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
                var right = f.Add(DarkMagician, CardLocation.MonsterZone, 1);
                var live = swap ? left : right;
                var spent = swap ? right : left;
                WithText(live, "During your Main Phase: You can Fusion Summon 1 Fusion Monster from your Extra Deck.");
                WithText(spent, "If this card is Special Summoned: You can add 1 monster from your Deck to your hand. " +
                    "If this card is in your hand (Quick Effect): You can discard this card; negate the activation.");
                var apk = f.Add(Apkallone, CardLocation.MonsterZone);
                Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "No field effect recognized");
                Is(f.Select(HintMsg.Disable, left, right), live.Id, "Ranked a card ID instead of the live effect");
            }
        });

        Run("Protect recovery against an offered grave negate with a payable cost", () =>
        {
            foreach (int id in new[] { Ripper, DarkMagician })
            {
                var f = new Fixture();
                var negate = f.Add(id, CardLocation.MonsterZone, 1);
                if (id != Ripper)
                    WithText(negate, "When an effect in the GY is activated (Quick Effect): You can detach 1 material; negate that effect.");
                negate.Overlays.Add(0);
                f.Add(Schism, CardLocation.Grave);
                var beast = f.Add(Beast, CardLocation.Grave);
                var construct = f.Add(Construct, CardLocation.Grave);
                var offered = new[] { beast, construct };
                int first = f.AI.OnSelectChain(offered, new[] { Desc(Beast, 1), Desc(Construct, 2) }, new[] { true, true });
                Require(first == 1, "Exposed recovery to the direct response");
                f.Chain(construct, false, 2);
                Require(f.AI.OnSelectChain(new[] { beast }, new[] { Desc(Beast, 1) }, new[] { true }) == 0,
                    "Refused the second grave trigger");
            }
        });

        Run("A visible summon limit is rebuilt after removal on the opposing turn", () =>
        {
            var f = ExecuteLevOpening();
            f.Duel.Player = 1;
            f.Duel.Turn = 4;
            f.AI.OnNewTurn();
            var lockBody = f.Add(Winda, CardLocation.MonsterZone);
            var enemy = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            enemy.IsSpecialSummoned = true;
            SetPrivate(f.Executor, "_opponentSpecialSummonsThisTurn", 1);
            f.Move(lockBody, CardLocation.Extra);
            var schism = f.Bot.GetSpells().Single(c => c.IsCode(Schism));
            Require(f.AI.OnSelectEffectYn(schism, 0), "Waited for another summon after the lock left");
            f.Chain(schism, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Apkallone), f.Extra(Winda)), Winda,
                "Did not restore the lost limit");
        });

        Run("Apkallone targets the returned Spellcaster after Rakshasa revives Alluring Dance", () =>
        {
            var f = new Fixture();
            f.Duel.Turn = 4;
            f.Duel.Player = 1;
            var first = Card(AmazonessSpellcaster, CardLocation.MonsterZone);
            first.Controller = 1;
            f.Chain(first, true, 0);
            f.Executor.OnChainSolved(1);
            f.EndChain();
            var chief = f.Add(50486289, CardLocation.MonsterZone, 1);
            var fighter = f.Add(AmazonessFighter, CardLocation.MonsterZone, 1);
            foreach (var monster in new[] { fighter, chief })
            {
                f.Chain(monster, true, 1);
                f.Executor.OnChainSolved(1);
                f.EndChain();
            }
            var spellcaster = f.Add(AmazonessSpellcaster, CardLocation.MonsterZone, 1);
            var dancer = f.Add(AlluringDance, CardLocation.MonsterZone, 1);
            dancer.IsSpecialSummoned = true;
            var apk = f.Add(Apkallone, CardLocation.MonsterZone);
            foreach (int id in new[] { Wendikuruhu, Squamata, Ariel })
            {
                var trigger = f.Add(id, CardLocation.Grave);
                f.Duel.CurrentChain.Add(trigger);
                f.Duel.CurrentChainInfo.Add(new ChainInfo(trigger, 0, Desc(id, 1)));
            }
            Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "Declined the available Fusion engine");
            f.Duel.CurrentChain.Add(apk);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(apk, 0, Desc(Apkallone, 0)));
            Is(f.Select(HintMsg.Disable, chief, fighter, spellcaster, dancer, apk,
                f.Add(Lev, CardLocation.SpellZone), f.Add(Schism, CardLocation.SpellZone)),
                AmazonessSpellcaster, "Lost the unused Fusion to a hand effect or past search");
        });
        Run("Apkallone respects the shared Fusion limit until next turn", () =>
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            var caster = f.Add(AmazonessSpellcaster, CardLocation.MonsterZone, 1);
            f.Chain(caster, true, 1);
            f.Executor.OnChainSolved(1);
            f.EndChain();
            var second = f.Add(AmazonessSpellcaster, CardLocation.MonsterZone, 1);
            var dancer = f.Add(AlluringDance, CardLocation.MonsterZone, 1);
            var apk = f.Add(Apkallone, CardLocation.MonsterZone);
            Require(!f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "Tried to negate effects with no remaining field use");
            f.Duel.Turn += 2;
            f.AI.OnNewTurn();
            Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "Fusion was still marked spent next turn");
            Is(f.Select(HintMsg.Disable, dancer, second), AmazonessSpellcaster, "Did not refresh the Fusion effect");
        });
        Run("A spent Fusion leaves Fighter battle protection as the useful field effect", () =>
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            var caster = f.Add(AmazonessSpellcaster, CardLocation.MonsterZone, 1);
            var fighter = f.Add(AmazonessFighter, CardLocation.MonsterZone, 1);
            foreach (var monster in new[] { caster, fighter })
            {
                f.Chain(monster, true, 1);
                f.Executor.OnChainSolved(1);
                f.EndChain();
            }
            var dancer = f.Add(AlluringDance, CardLocation.MonsterZone, 1);
            var apk = f.Add(Apkallone, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "Missed the remaining battle protection");
            Is(f.Select(HintMsg.Disable, dancer, caster, fighter), AmazonessFighter, "Fighter only spent the trap set");
        });
        Run("Apkallone can still stop a pending Alluring Dance search", () =>
        {
            var f = new Fixture();
            f.Duel.Player = 1;
            var caster = f.Add(AmazonessSpellcaster, CardLocation.MonsterZone, 1);
            var dancer = f.Add(AlluringDance, CardLocation.MonsterZone, 1);
            f.Chain(dancer, false, 2);
            var apk = f.Add(Apkallone, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "Missed the lower link");
            Is(f.Select(HintMsg.Disable, caster, dancer), AlluringDance, "Ignored a pending search");
        });
        Run("Apkallone stops the live set after the search has resolved", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            ClientCard dancer = f.Add(AlluringDance, CardLocation.MonsterZone, 1);
            f.Chain(dancer, true, 2);
            f.Executor.OnChainSolved(1);
            f.EndChain();
            ClientCard fighter = f.Add(AmazonessFighter, CardLocation.MonsterZone, 1);
            f.Chain(fighter, false, 1);
            ClientCard apk = f.Add(Apkallone, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "Declined the active set");
            Is(f.Select(HintMsg.Disable, dancer, fighter, apk), AmazonessFighter,
                "Targeted the completed search instead of the pending set");
        });

        Run("Apkallone follows the activating copy across a higher link", () =>
        {
            Fixture f = new Fixture();
            ClientCard idle = f.Add(AmazonessFighter, CardLocation.MonsterZone, 1);
            ClientCard live = f.Add(AmazonessFighter, CardLocation.MonsterZone, 1);
            f.Chain(live, false, 1);
            ClientCard higher = f.Add(RakshasaFormation, CardLocation.SpellZone, 1);
            f.Duel.CurrentChain.Add(higher);
            ChainInfo revival = new ChainInfo(higher, 1, Desc(RakshasaFormation, 0));
            revival.Targets.Add(f.Add(AmazonessSpellcaster, CardLocation.Grave, 1));
            f.Duel.CurrentChainInfo.Add(revival);
            ClientCard apk = f.Add(Apkallone, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "Missed a lower monster link");
            Require(ReferenceEquals(f.Select(HintMsg.Disable, idle, live), live),
                "Confused two copies of one monster");
        });

        Run("An already negated link does not outrank an available negate", () =>
        {
            Fixture f = new Fixture();
            ClientCard fighter = f.Add(AmazonessFighter, CardLocation.MonsterZone, 1);
            ClientCard infinity = f.Add(CyberDragonInfinity, CardLocation.MonsterZone, 1);
            f.Chain(fighter, false, 1);
            f.Duel.NegatedChainIndexList.Add(1);
            ClientCard apk = f.Add(Apkallone, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "Declined Infinity");
            Is(f.Select(HintMsg.Disable, fighter, infinity), CyberDragonInfinity, "Double negation");
        });

        Run("Confirming the same Schism applies Fusion, a second activation waits", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Add(Wendi, CardLocation.Grave);
            f.Add(Beast, CardLocation.Grave);
            ClientCard schism = f.Add(Schism, CardLocation.SpellZone);
            f.Chain(schism, false);
            Require(f.AI.OnSelectChain(new[] { schism }, new[] { 0 }, new[] { false }) == -1,
                "Attempted to chain a second activation");
            Require(f.AI.OnSelectEffectYn(schism, 0), "Rejected the same trap's Fusion prompt");
            Require(!f.AI.OnSelectEffectYn(schism, 0), "Spent the once-per-turn Fusion twice");
        });

        Run("Spent Schism and flip leave El Fusion to lock a pending revival", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            ClientCard el = f.Add(ElFusion, CardLocation.SpellZone, 0, true);
            f.Add(Schism, CardLocation.SpellZone);
            f.Add(Wendikuruhu, CardLocation.MonsterZone);
            f.Add(Ariel, CardLocation.MonsterZone, 0, true);
            f.Add(Squamata, CardLocation.MonsterZone);
            f.Add(Apkallone, CardLocation.MonsterZone);
            f.Add(AmazonessFighter, CardLocation.MonsterZone, 1);
            f.Duel.LastSummonPlayer = 1;
            f.Executor.OnSpSummoned();
            f.Executor.OnSpSummoned();
            var used = (HashSet<int>)typeof(Shaddoll2025Executor).GetField("_usedEffects", Flags).GetValue(f.Executor);
            used.Add(Schism);
            used.Add(Wendikuruhu);
            f.Chain(f.Add(DramaticRescue, CardLocation.SpellZone, 1), false);
            Require(f.AI.OnSelectEffectYn(el, 0), "Waited for an unavailable Schism");
            f.Chain(el, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Construct), f.Extra(Winda)),
                Winda, "Missed the follow-up lock with spent bodies");
        });

        Run("Apkallone declines its optional negate without an enemy target", () =>
        {
            Fixture f = new Fixture();
            ClientCard apkallone = f.Add(Apkallone, CardLocation.MonsterZone);
            f.Add(Wendi, CardLocation.MonsterZone);
            Require(!f.AI.OnSelectEffectYn(apkallone, Desc(Apkallone, 0)),
                "Apkallone activated only to negate a friendly card");
        });

        Run("Apkallone targets the live enemy card instead of itself", () =>
        {
            Fixture f = new Fixture();
            ClientCard apkallone = f.Add(Apkallone, CardLocation.MonsterZone);
            ClientCard enemy = f.Add(BlueEyesAlternative, CardLocation.MonsterZone, 1);
            Require(f.AI.OnSelectEffectYn(apkallone, Desc(Apkallone, 0)),
                "Apkallone declined a useful enemy negate");
            f.Chain(apkallone, true);
            Is(f.Select(HintMsg.Disable, apkallone, enemy), BlueEyesAlternative,
                "Apkallone selected a friendly negate target");
        });

        Run("Apkallone does not spend a negate on a Normal Monster", () =>
        {
            var f = new Fixture();
            var apk = f.Add(Apkallone, CardLocation.MonsterZone);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(!f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "Tried to negate flavor text");
        });

        Run("A visible detach cost changes which interruption is available", () =>
        {
            foreach (bool payable in new[] { false, true })
            {
                var f = new Fixture();
                f.Duel.Player = 1;
                var counter = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
                var other = f.Add(DarkMagician, CardLocation.MonsterZone, 1);
                WithText(counter, "When a monster effect is activated (Quick Effect): You can detach 1 material; negate the activation.");
                WithText(other, "During your Main Phase: You can Special Summon 1 monster from your hand.");
                if (payable) counter.Overlays.Add(0);
                var apk = f.Add(Apkallone, CardLocation.MonsterZone);
                Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "No available effect found");
                Is(f.Select(HintMsg.Disable, counter, other), payable ? counter.Id : other.Id, "Ignored the public material count");
            }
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
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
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

        Run("Resh chains before two opposing summons and revives Winda face-up", () =>
        {
            Fixture f = new Fixture();
            ClientCard resh = BattleResh(f, true, true);
            Require(f.AI.OnSelectChain(new[] { resh }, new[] { Desc(Resh, 0) }, new[] { false }) == 0,
                "Waited until the attack instead of chaining to Formation");
            // Target selection precedes the server announcing Resh as a chain link.
            ClientCard winda = f.Bot.Graveyard.Single(c => c.IsCode(Winda));
            Is(f.Select(HintMsg.SpSummon, f.Bot.Graveyard.First(c => c.IsCode(Beast)),
                winda), Winda, "Missed Winda as the revival target");
            f.Duel.CurrentChain.Add(resh);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(resh, 0, Desc(Resh, 0)));
            f.Duel.SolvingChainIndex = 4;
            Require(f.Executor.OnSelectPosition(Winda, new[] { CardPosition.FaceDownDefence,
                CardPosition.FaceUpDefence }) == CardPosition.FaceUpDefence, "Revived Winda face-down");
        });

        Run("Resh waits on one summon before the second commitment", () =>
        {
            Fixture f = new Fixture();
            ClientCard resh = BattleResh(f, true, false);
            Require(!f.AI.OnSelectEffectYn(resh, Desc(Resh, 0)), "Spent Resh before El Fusion");
        });

        Run("Resh cannot rebuild the lock with an unsummoned Winda", () =>
        {
            Fixture f = new Fixture();
            ClientCard resh = BattleResh(f, false, true);
            Require(!f.AI.OnSelectEffectYn(resh, Desc(Resh, 0)), "Treated a dumped Fusion as revivable");
        });

        Run("A live Winda already covers the opposing chain", () =>
        {
            Fixture f = new Fixture();
            ClientCard resh = BattleResh(f, true, true);
            f.Add(Winda, CardLocation.MonsterZone);
            Require(!f.AI.OnSelectEffectYn(resh, Desc(Resh, 0)), "Duplicated the Winda lock");
        });

        Run("Keep Resh in hand against a live Triangle even after last turn's wipe", () =>
        {
            Fixture f = new Fixture();
            ClientCard triangle = f.Add(TriangleEcstasy, CardLocation.MonsterZone, 1);
            ResolveTriangle(f, triangle);
            f.Duel.Turn = 3;
            f.AI.OnNewTurn();
            f.Add(Lev, CardLocation.SpellZone);
            f.Add(Winda, CardLocation.MonsterZone);
            Require(!WouldSetResh(f), "Set Resh into a refreshed backrow wipe");
        });

        Run("Set Resh after Triangle resolves but respect another live copy", () =>
        {
            Fixture f = new Fixture();
            ResolveTriangle(f, f.Add(TriangleEcstasy, CardLocation.MonsterZone, 1));
            Require(WouldSetResh(f), "Held Resh after the only wipe was spent");
            f.Add(TriangleEcstasy, CardLocation.MonsterZone, 1);
            Require(!WouldSetResh(f), "Treated a second Triangle as spent");
        });

        Run("Face-down and disabled Triangle do not block setting Resh", () =>
        {
            Fixture f = new Fixture();
            f.Add(TriangleEcstasy, CardLocation.MonsterZone, 1, true);
            ClientCard disabled = f.Add(TriangleEcstasy, CardLocation.MonsterZone, 1);
            Set(disabled, "Disabled", 1);
            Require(WouldSetResh(f), "Held Resh without a visible live wipe");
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

        Run("Wendi saves the last Grysta for a pending Squamata send", () =>
        {
            Fixture f = new Fixture();
            f.Add(Grysta, CardLocation.Hand);
            var squamata = f.Add(Squamata, CardLocation.Grave);
            var wendi = f.Add(Wendi, CardLocation.Grave);
            f.Chain(squamata, false, 1);
            f.Duel.CurrentChain.Add(wendi);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(wendi, 0, Desc(Wendi, 1)));
            f.Duel.SolvingChainIndex = 2;
            Is(f.Select(HintMsg.SpSummon, Card(Grysta, CardLocation.Deck), Card(Squamata, CardLocation.Deck)),
                Squamata, "Wendi consumed the only remaining Fusion trigger");
        });

        Run("Faimena and Scheiren leave Construct and Schism materials for the Lev finish", () =>
        {
            Fixture f = new Fixture();
            f.Add(Lev, CardLocation.SpellZone);
            f.Add(Construct, CardLocation.MonsterZone);
            f.Add(Mesh, CardLocation.Grave);
            f.Add(Hedgehog, CardLocation.Grave);
            f.Add(Void, CardLocation.Hand);
            f.Add(Wendi, CardLocation.Hand);
            var faimena = f.Add(Faimena, CardLocation.Hand);
            Require(!f.AI.OnSelectEffectYn(faimena, Desc(Faimena, 0)), "Faimena fused before Void");
            f.Add(Schism, CardLocation.Hand);
            f.Add(ElFusion, CardLocation.Hand);
            var scheiren = f.Add(Scheiren, CardLocation.Grave);
            Require(!f.AI.OnSelectEffectYn(scheiren, Desc(Scheiren, 1)), "Scheiren recycled the only DARK");
        });

        Run("Construct resolves its send before Void when Hedgehog is already in hand", () =>
        {
            Fixture f = new Fixture();
            f.Add(Lev, CardLocation.SpellZone);
            f.Add(Mesh, CardLocation.Grave);
            f.Add(Squamata, CardLocation.Removed);
            f.Add(Hedgehog, CardLocation.Hand);
            f.Add(Schism, CardLocation.Hand);
            f.Add(Void, CardLocation.Hand);
            var construct = f.Add(Construct, CardLocation.MonsterZone);
            f.Chain(construct, true);
            Is(f.Select(HintMsg.ToGrave, Card(Wendi, CardLocation.Deck), Card(Beast, CardLocation.Deck),
                Card(Resh, CardLocation.Deck)), Resh, "Construct spent the Wendi needed by Void");
        });

        Run("Wendikuruhu waits for the available Ariel Set before flipping Grysta", () =>
        {
            Fixture f = new Fixture();
            f.Add(Lev, CardLocation.SpellZone);
            f.Add(Squamata, CardLocation.Removed);
            f.Add(Ariel, CardLocation.Hand);
            f.Add(Beast, CardLocation.MonsterZone);
            f.Add(Grysta, CardLocation.MonsterZone, 0, true);
            var wind = f.Add(Wendikuruhu, CardLocation.MonsterZone);
            Require(!f.AI.OnSelectEffectYn(wind, Desc(Wendikuruhu, 0)),
                "Spent the flip on Grysta before setting Ariel");
        });

        Run("Construct supplies a DARK when Wendi was already drawn", () =>
        {
            Fixture f = new Fixture();
            f.Add(Lev, CardLocation.SpellZone);
            f.Add(Mesh, CardLocation.Grave);
            f.Add(Wendi, CardLocation.Hand);
            f.Add(Schism, CardLocation.Hand);
            f.Add(ElFusion, CardLocation.Hand);
            var construct = f.Add(Construct, CardLocation.MonsterZone);
            f.Chain(construct, true);
            Is(f.Select(HintMsg.ToGrave, Card(Resh, CardLocation.Deck), Card(Beast, CardLocation.Deck)),
                Beast, "The board had Schism but no DARK for Winda");
        });

        Run("Void keeps a unique Squamata, Wendi or Ariel for the searched Lev", () =>
        {
            foreach (int id in new[] { Squamata, Wendi, Ariel })
            {
                Fixture f = new Fixture();
                var spell = f.Add(Void, CardLocation.SpellZone);
                var piece = f.Add(id, CardLocation.Hand);
                var lev = f.Add(Lev, CardLocation.Hand);
                var trap = f.Add(Schism, CardLocation.Hand);
                var ash = f.Add(Ash, CardLocation.Hand);
                f.Chain(spell, true);
                Is(f.Select(HintMsg.Discard, piece, lev, trap, ash), Ash, "Discard broke Lev with card " + id);
            }
        });

        Run("Scheiren replans when a hand response lets Purulia draw Squamata", () =>
        {
            Fixture f = new Fixture();
            ClientCard scheiren = f.Add(Scheiren, CardLocation.Hand);
            ClientCard purulia = f.Add(Purulia, CardLocation.Hand);
            ClientCard wendi = f.Add(Wendi, CardLocation.Hand);
            f.Add(Dragon, CardLocation.Hand);
            f.Add(Hedgehog, CardLocation.Hand);
            Is(f.SelectIdle(Offer(scheiren, 0)), Scheiren, "Expected the offered mill starter");
            f.Chain(scheiren, false);
            Require(!f.AI.OnSelectEffectYn(purulia, 0), "Purulia chained to our starter without a response");
            var unknown = new ClientCard(0, CardLocation.Hand, 0, 0) { Controller = 1 };
            f.Duel.CurrentChain.Add(unknown);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(unknown, 1, 0));
            f.Duel.LastChainPlayer = 1;
            Require(f.AI.OnSelectEffectYn(purulia, 0), "Purulia missed the empty-field hand response");
            f.Add(Izuna, CardLocation.MonsterZone, 1).IsSpecialSummoned = true;
            ClientCard drawn = f.Add(Squamata, CardLocation.Hand);
            f.Duel.SolvingChainIndex = 1;
            Is(f.Select(HintMsg.ToGrave, wendi, drawn), Squamata, "Scheiren ignored the new starter");
        });

        Run("Squamata builds control before chasing Lupis with Ariel", () =>
        {
            Fixture f = new Fixture();
            f.Add(Wendi, CardLocation.Grave);
            f.Add(Grysta, CardLocation.MonsterZone, 0, true);
            f.Add(Scheiren, CardLocation.MonsterZone);
            f.Add(Lupis, CardLocation.Grave, 1);
            f.Add(Izuna, CardLocation.MonsterZone, 1).IsSpecialSummoned = true;
            ClientCard squamata = f.Add(Squamata, CardLocation.Grave);
            f.Chain(squamata, true, 1);
            Is(f.Select(HintMsg.ToGrave, Card(Ariel, CardLocation.Deck), Card(Grysta, CardLocation.Deck)),
                Grysta, "Ariel displaced a live GY Fusion");
            f.EndChain();
            ClientCard grysta = f.Add(Grysta, CardLocation.Grave);
            Require(f.AI.OnSelectEffectYn(grysta, Desc(Grysta, 1)), "Grysta did not start the follow-up Fusion");
            f.Chain(grysta, true, 1);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Apkallone), f.Extra(Winda), f.Extra(Wendikuruhu)),
                Wendikuruhu, "Failed to keep a live flip engine");
        });

        Run("Wendikuruhu saves the only removal flip in a quiet End Phase", () =>
        {
            Fixture f = ExecuteLevOpening();
            f.Duel.Turn = 2;
            f.Duel.Player = 1;
            f.AI.OnNewTurn();
            f.Add(Winda, CardLocation.MonsterZone);
            f.Duel.Phase = DuelPhase.End;
            f.AI.OnNewPhase();
            ClientCard wendik = f.Bot.GetMonsters().First(c => c.IsCode(Wendikuruhu));
            Require(!f.AI.OnSelectEffectYn(wendik, Desc(Wendikuruhu, 0)), "Squamata wasted to reset Ariel");
        });

        Run("Void breaks an equipped Georgius through a confirmed Extra Deck summon", () =>
        {
            Fixture f = new Fixture();
            var geo = f.Add(Georgius, CardLocation.MonsterZone, 1);
            var luin = f.Add(Luin, CardLocation.SpellZone, 1);
            luin.SetEquipTarget(geo);
            var baronne = f.Add(84815190, CardLocation.MonsterZone, 1);
            baronne.IsSpecialSummoned = true;
            var spell = f.Add(Void, CardLocation.Hand);
            var hedgehog = f.Add(Hedgehog, CardLocation.Hand);
            var grysta = f.Add(Grysta, CardLocation.Hand);
            var purulia = f.Add(Purulia, CardLocation.Hand);
            Require(!f.AI.OnSelectEffectYn(spell, 0), "Assumed deck materials based on type alone");
            f.Executor.OnMove(baronne, 1, (int)CardLocation.Extra, 1, (int)CardLocation.MonsterZone);
            Is(f.SelectIdle(Offer(spell, 0)), Void, "Void passed under the grave lock");
            Is(f.Select(HintMsg.Confirm, hedgehog, grysta), Hedgehog, "Wrong reveal");
            f.Move(spell, CardLocation.SpellZone);
            f.Chain(spell, true);
            var pair = f.Select(HintMsg.AddToHand, 2, 2, Card(Lev, CardLocation.Deck),
                Card(ElFusion, CardLocation.Deck), Card(Fusion, CardLocation.Deck), Card(Schism, CardLocation.Deck));
            Has(pair, Fusion, "Missing Shaddoll Fusion");
            Has(pair, Schism, "Missing follow-up Schism");
            var fusion = f.Add(Fusion, CardLocation.Hand);
            var trap = f.Add(Schism, CardLocation.Hand);
            var discard = f.Select(HintMsg.Discard, hedgehog, purulia, grysta, fusion, trap);
            Require(discard != fusion && discard != trap, "Discarded the answer or follow-up");
            f.Move(discard, CardLocation.Grave);
            f.Move(spell, CardLocation.Grave);
            f.EndChain();
            Is(f.SelectIdle(Offer(fusion, 0)), Fusion, "Did not use the deck window");
            f.Move(fusion, CardLocation.SpellZone);
            f.Chain(fusion, true);
            var apk = f.Extra(Apkallone);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda), f.Extra(Construct), apk), Apkallone,
                "Failed to choose an on-field answer");
            var materials = f.Select(HintMsg.FusionMaterial, 2, 2, Card(Wendi, CardLocation.Deck),
                Card(Squamata, CardLocation.Deck), Card(Dragon, CardLocation.Deck));
            Has(materials, Wendi, "Apkallone requires different attributes");
            f.Move(apk, CardLocation.MonsterZone);
            f.EndChain();
            Require(f.AI.OnSelectEffectYn(apk, Desc(Apkallone, 0)), "Negation never activated");
            Is(f.Select(HintMsg.Target, baronne, geo, luin), Georgius, "Left the GY lock in place");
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

        Run("Faimena defends an empty board at the last Main Phase 1 window", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Duel.Turn = 3;
            var quick = f.Add(Faimena, CardLocation.Hand);
            var dragon = f.Add(Dragon, CardLocation.Hand);
            var cartesia = f.Add(Cartesia, CardLocation.Hand);
            f.Add(Schism, CardLocation.Hand);
            Func<int, int> choose = timing => f.AI.OnSelectChain(new[] { quick },
                new[] { Desc(Faimena, 0) }, new[] { false }, timing);
            Require(choose(4) == -1, "Spent Faimena without an attacker");
            f.Add(26077387, CardLocation.MonsterZone, 1);
            Require(choose(64) == -1, "Spent the last Fusion on a routine summon prompt");
            f.Duel.Phase = DuelPhase.Main2;
            Require(choose(4) == -1, "Treated Main Phase 2 as a pending battle");
            f.Duel.Phase = DuelPhase.Main1;
            Require(choose(4) == 0, "Passed into battle with an empty board and a legal defender");
            f.Move(quick, CardLocation.Grave);
            f.Chain(quick, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Granguignol)), Granguignol, "Missing defender");
            var materials = f.Select(HintMsg.FusionMaterial, 2, 2, cartesia, dragon);
            Has(materials, Dragon, "Lost the DARK material");
            Has(materials, Cartesia, "Lost Cartesia");
        });

        Run("A covered field does not need a last-window Faimena defender", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            f.Duel.Turn = 3;
            var quick = f.Add(Faimena, CardLocation.Hand);
            f.Add(Cartesia, CardLocation.Hand);
            f.Add(Dragon, CardLocation.Hand);
            f.Add(BlueEyes, CardLocation.MonsterZone);
            f.Add(AmazonessFighter, CardLocation.MonsterZone, 1);
            Require(f.AI.OnSelectChain(new[] { quick }, new[] { Desc(Faimena, 0) }, new[] { false }, 4) == -1,
                "Spent Faimena on a weaker attacker despite an established body");
        });

        Run("Schism keeps the DARK send and lock regardless of Extra menu order", () =>
        {
            foreach (int order in new[] { 0, 1, 2 })
            {
                Fixture f = new Fixture();
                f.Duel.Player = 1;
                f.Duel.Turn = 3;
                f.Add(Grysta, CardLocation.MonsterZone, 0, true);
                f.Add(Squamata, CardLocation.MonsterZone, 0, true);
                f.Add(Ariel, CardLocation.MonsterZone);
                f.Add(ElFusion, CardLocation.SpellZone, 0, true);
                f.Add(Dragon, CardLocation.Hand);
                f.Add(Cartesia, CardLocation.Hand);
                f.Add(Faimena, CardLocation.Hand);
                foreach (int id in new[] { Droll, Void, Mesh, Lev, Wendi, Hedgehog, Fusion })
                    f.Add(id, CardLocation.Grave);
                var link = f.Add(75147529, CardLocation.MonsterZone, 1);
                var trap = f.Add(Schism, CardLocation.SpellZone, 0, true);
                f.Duel.LastSummonPlayer = 1;
                f.Executor.OnSpSummoned();
                Require(f.AI.OnSelectChain(new[] { trap }, new[] { 0 }, new[] { false }) == 0,
                    "Refused Schism against the first DARK summon");
                trap.Position = (int)CardPosition.FaceUpAttack;
                f.Chain(trap, false);
                Require(f.AI.OnSelectEffectYn(trap, 0), "Declined the Schism confirmation");
                f.Chain(trap, true);
                var menu = new List<ClientCard> { f.Extra(Mesh), f.Extra(Shekhinaga),
                    f.Extra(19261966), f.Extra(Apkallone) };
                if (order != 2) menu.Insert(order == 0 ? menu.Count : 0, f.Extra(Winda));
                Is(f.Select(HintMsg.SpSummon, menu.ToArray()), order == 2 ? Apkallone : Winda,
                    "Lost the DARK send or ignored the offered lock, order " + order);
                if (order != 2)
                {
                    var available = f.Bot.GetGraveyardMonsters().Concat(f.Bot.GetMonsters()).ToArray();
                    var first = f.Select(HintMsg.FusionMaterial, available);
                    var second = f.Select(HintMsg.FusionMaterial, available.Where(c => c != first &&
                        (first.HasAttribute(CardAttribute.Dark) || c.HasAttribute(CardAttribute.Dark))).ToArray());
                    Require(first.Location == CardLocation.Grave && second.Location == CardLocation.Grave,
                        "Spent a monster on the field despite a legal graveyard pair");
                    Require(first.IsCode(Hedgehog) || second.IsCode(Hedgehog),
                        "Missing the DARK material for Winda");
                }
                Require(ReferenceEquals(f.Select(HintMsg.ToGrave, link), link), "Lost the DARK removal");
            }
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
            // If already committed, the only opposing monster is a Normal
            // Monster. The delayed negate has no effect to stop.
            f.Chain(faimena, true);
            Is(f.Select(HintMsg.SpSummon, f.Extra(Winda), f.Extra(Apkallone)), Winda,
                "Faimena chose an empty negate over the summon limit");

            Fixture turnZero = new Fixture();
            turnZero.Duel.Player = 1;
            ClientCard quickFaimena = turnZero.Add(Faimena, CardLocation.Hand);
            ClientCard wendi = turnZero.Add(Wendi, CardLocation.Hand);
            ClientCard squamata = turnZero.Add(Squamata, CardLocation.Hand);
            ClientCard ash = turnZero.Add(Ash, CardLocation.Hand);
            Require(turnZero.AI.OnSelectEffectYn(quickFaimena, Desc(Faimena, 0)),
                "Faimena rejected a legal turn-zero Quick Fusion");
            turnZero.Move(quickFaimena, CardLocation.Grave);
            turnZero.Chain(quickFaimena, true);
            Is(turnZero.Select(HintMsg.SpSummon, Card(Winda, CardLocation.Extra),
                Card(Construct, CardLocation.Extra)), Winda,
                "Faimena did not establish the turn-zero Winda option");
            IList<ClientCard> materials = turnZero.Select(HintMsg.FusionMaterial, 2, 2,
                wendi, squamata, ash);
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

    // Local scripted opponent for the native regression. This client sees its own
    // offers only and never installs a new production deck registration.
    private sealed class AshOpponent : Executor
    {
        public AshOpponent(GameAI ai, Duel duel, int target) : base(ai, duel)
        {
            // Wait for the requested public chain link. The host decides
            // whether Ash can actually respond to that effect.
            AddExecutor(ExecutorType.Activate, Ash, () =>
            {
                var link = duel.CurrentChainInfo.LastOrDefault();
                return duel.Turn == 1 && link != null && link.ActivatePlayer == 1 &&
                    (link.ActivateLocation == CardLocation.Grave || link.ActivateLocation == CardLocation.MonsterZone ||
                     link.ActivateLocation == CardLocation.SpellZone) && link.IsActivateCode(target);
            });
        }
    }

    private sealed class SchismOpponent : Executor
    {
        public SchismOpponent(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, MaxxC, () =>
            {
                ChainInfo link = duel.CurrentChainInfo.LastOrDefault();
                return duel.Turn == 1 && link != null && link.ActivatePlayer == 1 &&
                    link.ActivateLocation == CardLocation.Hand && link.IsActivateCode(Scheiren);
            });
            AddExecutor(ExecutorType.Activate, 32807846); // Reinforcement of the Army
        }
    }

    private const int AlluringDance = 17101624;

    private sealed class DanceOpponent : Executor
    {
        public DanceOpponent(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Summon, AmazonessSpellcaster);
            AddExecutor(ExecutorType.Activate, AmazonessSpellcaster, () =>
                duel.CurrentChain.Count == 0 && Card.Location == CardLocation.MonsterZone);
            AddExecutor(ExecutorType.Activate, AlluringDance, () =>
                Card.Location == CardLocation.MonsterZone ||
                duel.CurrentChainInfo.Any(link => link.ActivatePlayer == 1 && link.IsActivateCode(Veiler)));
            AddExecutor(ExecutorType.Activate, AmazonessFighter);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (min == 1 && max >= 1)
            {
                ClientCard pick = cards.FirstOrDefault(c => c.Controller == 0 &&
                    (c.Location == CardLocation.MonsterZone && c.IsCode(AmazonessSpellcaster) ||
                     c.Location == CardLocation.Deck && c.IsCode(AmazonessFighter, DramaticRescue)));
                if (pick != null) return new List<ClientCard> { pick };
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }
    }

    private sealed class K9Opponent : Executor
    {
        public K9Opponent(GameAI ai, Duel duel) : base(ai, duel)
        {
            AddExecutor(ExecutorType.Activate, Izuna);
            AddExecutor(ExecutorType.Activate, Lupis);
            AddExecutor(ExecutorType.Activate, Ripper);
        }

        public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
        {
            if (min == 1 && max >= 1)
            {
                ClientCard target = cards.FirstOrDefault(c => c.Controller == 0 &&
                    (c.Location == CardLocation.Deck && c.IsCode(Lupis) ||
                     c.Location == CardLocation.Extra && c.IsCode(Ripper)));
                if (target != null) return new List<ClientCard> { target };
            }
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }
    }

    private const int Izuna = 92248362, Lupis = 91025875, Ripper = 27420823;
    private const int Georgius = 70522875, Luin = 12496261;

    private static int RunOpponent(string[] args)
    {
        Config.Load(args);
        NamedCardsManager.Init(Config.GetString("DbPath"));
        DecksManager.Init();
        typeof(WindBot.Program).GetField("Rand", Flags).SetValue(null, new Random(1));
        var client = new GameClient(new WindBotInfo
        {
            Name = "OpponentQA", Host = "127.0.0.1", Port = Config.GetInt("Port", 0),
            Hand = 2, Deck = "OldSchool", DeckFile = Config.GetString("DeckFile"), Debug = true, Chat = false
        });
        try
        {
            client.Start();
            var behavior = typeof(GameClient).GetField("_behavior", Flags).GetValue(client);
            var ai = (GameAI)typeof(GameBehavior).GetField("_ai", Flags).GetValue(behavior);
            var duel = (Duel)typeof(GameBehavior).GetField("_duel", Flags).GetValue(behavior);
            if (args.Contains("Deck=DanceFixture"))
                ai.Executor = new DanceOpponent(ai, duel);
            else if (args.Contains("Deck=SchismFixture"))
                ai.Executor = new SchismOpponent(ai, duel);
            else if (args.Contains("Deck=AshFixture"))
                ai.Executor = new AshOpponent(ai, duel, Config.GetInt("AshTarget", 0));
            else
                ai.Executor = new K9Opponent(ai, duel);
            while (client.Connection.IsConnected)
            {
                client.Tick();
                System.Threading.Thread.Sleep(1);
            }
            return 0;
        }
        finally
        {
            if (client.Connection != null) client.Connection.Close();
            client.CloseTrace();
        }
    }

    private static int Main(string[] args)
    {
        if (args.Contains("Deck=DanceFixture") || args.Contains("Deck=K9Fixture") || args.Contains("Deck=AshFixture") ||
            args.Contains("Deck=SchismFixture")) return RunOpponent(args);
        if (args.Length != 3) return 2;
        bool passed = false;
        Dictionary<string, object> report = new Dictionary<string, object>();
        try
        {
            WindBot.Config.Load(new string[0]);
            NamedCardsManager.Init(Path.GetFullPath(args[0]));
            ParseDeck(args[1]);
            Decisions();
            passed = Results.All(result => (bool)result["passed"]);
            report["databaseSha256"] = Hash(args[0]);
            report["deckSha256"] = Hash(args[1]);
            report["executableSha256"] = Hash(typeof(Executor).Assembly.Location);
            report["mainCount"] = MainDeck.Count;
            report["extraCount"] = ExtraDeck.Count;
            report["sideCount"] = SideDeck.Count;
            report["results"] = Results;
            report["levComboEvidence"] = LevComboEvidence;
            report["evidence"] = "Deterministic compiled-executor route replay using the selected script semantics; no Lua engine execution.";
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
