using System;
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
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

// Synthetic legal offers exercise the real dispatcher and Mikanko prompt callbacks.
// These checks do not execute Lua or establish competitive duel strength.
internal static class MikankoChecks
{
    private const int Nibiru = 27204311, Jizukiru = 63941210, ThunderKing = 48770333;
    private const int LavaGolem = 102380, Sanaki = 11161666, HaRe = 18377261;
    private const int HuLi = 6327734, Ohime = 81260679, GreatCeremony = 44649322;
    private const int NobleTwins = 84550369, WaterArabesque = 43527730;
    private const int DoubleEdgedSword = 41927278, FireDance = 80044027;
    private const int Rivalry = 78199891, Uzuhime = 57566760;
    private const int BlueEyes = 89631139, Baronne = 84815190;
    private const int Diviner = 92919429, ArcLight = 79606837, Ntss = 80532587;
    private const int Nadir = 1984618, Maximus = 95679145, Garura = 11765832;
    private const int Spiritwalk = 53174748, Promise = 42705243, Ring = 40678060, Nini = 54862960;
    private static readonly Type ExecutorClass = typeof(Executor).Assembly.GetType("WindBot.Game.AI.Decks.MikankoExecutor");
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static readonly List<Dictionary<string, object>> Results = new List<Dictionary<string, object>>();
    private static readonly List<int> MainDeck = new List<int>();
    private static readonly List<int> ExtraDeck = new List<int>();

    private sealed class Fixture
    {
        internal readonly Duel Duel = new Duel();
        internal readonly GameAI AI;
        internal readonly Executor Executor;
        internal ClientField Bot { get { return Duel.Fields[0]; } }

        internal Fixture()
        {
            Duel.Fields[0].Init(MainDeck.Count, 0, 0);
            Duel.Fields[1].Init(40, 0, 1);
            Duel.Fields[0].LifePoints = 8000;
            Duel.Fields[1].LifePoints = 8000;
            Bot.SetInitialDeck(MainDeck.Select(NamedCard.Get));
            foreach (int id in ExtraDeck)
                Bot.ExtraDeck.Add(Card(id, CardLocation.Extra));
            Duel.Turn = 1;
            Duel.Player = 0;
            Duel.Phase = DuelPhase.Main1;
            Duel.IsNewRule = true;
            Duel.IsNewRule2020 = true;
            GameClient client = new GameClient(new WindBotInfo { Chat = false, Deck = "Mikanko", Dialog = "default" });
            AI = new GameAI(client, Duel);
            Executor = (Executor)Activator.CreateInstance(ExecutorClass, AI, Duel);
            AI.Executor = Executor;
            Executor.Deck = "AI_Mikanko";
            AI.OnNewTurn();
            AI.OnNewPhase();
        }

        internal ClientCard Add(int id, CardLocation location, int controller = 0)
        {
            ClientCard card = Card(id, location);
            card.Controller = controller;
            ClientField field = Duel.Fields[controller];
            if (location == CardLocation.Hand)
                field.Hand.Add(card);
            else if (location == CardLocation.Grave)
                field.Graveyard.Add(card);
            else if (location == CardLocation.MonsterZone)
            {
                int slot = Array.FindIndex(field.MonsterZone, value => value == null);
                card.Sequence = slot;
                field.MonsterZone[slot] = card;
            }
            else if (location == CardLocation.SpellZone)
            {
                int slot = Array.FindIndex(field.SpellZone, value => value == null);
                card.Sequence = slot;
                field.SpellZone[slot] = card;
            }
            if (controller == 0 && MainDeck.Contains(id))
            {
                typeof(ClientField).GetMethod("TrackRemoveFromDeck", Flags).Invoke(Bot, new object[] { id });
                if (Bot.Deck.Count > 0)
                    Bot.Deck.RemoveAt(Bot.Deck.Count - 1);
            }
            return card;
        }

        internal void Resolve(ClientCard source)
        {
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.CurrentChain.Add(source);
            Duel.CurrentChainInfo.Add(new ChainInfo(source, source.Controller, 0));
            Duel.LastChainPlayer = source.Controller;
            Duel.SolvingChainIndex = 1;
        }

        internal IList<ClientCard> Select(int hint, int min, int max, params ClientCard[] offered)
        {
            IList<ClientCard> result = AI.OnSelectCard(offered, min, max, hint, false);
            Require(result != null && result.Count >= min && result.Count <= max,
                "Selection count was outside the server bounds");
            Require(result.All(offered.Contains), "Selection fabricated a card outside the offer");
            return result;
        }

        internal MainPhaseAction OfferSpecial(ClientCard card)
        {
            MainPhase main = new MainPhase { CanEndPhase = true, CanBattlePhase = false };
            main.SpecialSummonableCards.Add(card);
            Duel.MainPhase = main;
            return AI.OnSelectIdleCmd(main);
        }
    }

    private static ClientCard Card(int id, CardLocation location)
    {
        ClientCard card = new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = 0 };
        foreach (string property in new[] { "Type", "Level", "Race", "Attribute", "Attack", "Defense" })
            typeof(ClientCard).GetProperty(property).SetValue(card,
                card.Data.GetType().GetProperty(property).GetValue(card.Data, null), null);
        Set(card, "BaseAttack", card.Data.Attack);
        return card;
    }

    private static void Set(ClientCard card, string property, int value)
    {
        typeof(ClientCard).GetProperty(property).SetValue(card, value, null);
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition)
            throw new InvalidOperationException(reason);
    }

    private static void IsCard(IList<ClientCard> selected, int id)
    {
        Require(selected.Count == 1 && selected[0].Id == id,
            "Expected " + id + "; got " + string.Join(",", selected.Select(c => c.Id)));
    }

    private static void Run(string name, Action test)
    {
        Stopwatch watch = Stopwatch.StartNew();
        bool passed = false;
        string detail = "passed";
        try
        {
            test();
            passed = true;
        }
        catch (Exception error)
        {
            detail = (error.InnerException ?? error).Message;
        }
        Results.Add(new Dictionary<string, object>
        {
            { "name", name }, { "passed", passed },
            { "elapsedMs", watch.ElapsedMilliseconds }, { "detail", detail }
        });
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name + ": " + detail);
    }

    private static void Effects()
    {
        Run("Mikanko selects the first turn for the updated control deck", () =>
        {
            Fixture f = new Fixture();
            Require(f.Executor.OnSelectHand(), "Executor selected the second turn");
        });
        Run("Ohime searches Water Arabesque when the route is missing", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(Ohime, CardLocation.Hand));
            IsCard(f.Select(HintMsg.AddToHand, 1, 1,
                Card(FireDance, CardLocation.Deck), Card(WaterArabesque, CardLocation.Deck)), WaterArabesque);
        });
        Run("Ohime discards Great Ceremony for graveyard value", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(Ohime, CardLocation.Hand));
            IsCard(f.Select(HintMsg.Discard, 1, 1,
                Card(WaterArabesque, CardLocation.Hand), Card(GreatCeremony, CardLocation.Hand)), GreatCeremony);
        });
        Run("Noble Twins sends Great Ceremony", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(NobleTwins, CardLocation.SpellZone));
            IsCard(f.Select(HintMsg.ToGrave, 1, 1,
                Card(FireDance, CardLocation.Deck), Card(GreatCeremony, CardLocation.Deck)), GreatCeremony);
        });
        Run("Noble Twins sets Great Ceremony when Ohime is ready", () =>
        {
            Fixture f = new Fixture();
            f.Add(Ohime, CardLocation.Hand);
            f.Resolve(f.Add(NobleTwins, CardLocation.SpellZone));
            IsCard(f.Select(HintMsg.Set, 1, 1,
                Card(Rivalry, CardLocation.Deck), Card(GreatCeremony, CardLocation.Deck)), GreatCeremony);
        });
        Run("Water Arabesque recruits Sanaki before Ha-Re", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(WaterArabesque, CardLocation.SpellZone));
            IsCard(f.Select(HintMsg.SpSummon, 1, 1,
                Card(Sanaki, CardLocation.Deck), Card(HaRe, CardLocation.Deck), Card(HuLi, CardLocation.Deck)), Sanaki);
        });
        Run("Sanaki is not treated as a battle-damage reflector", () =>
        {
            Fixture f = new Fixture();
            ClientCard sanaki = f.Add(Sanaki, CardLocation.MonsterZone);
            ClientCard enemy = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(f.Executor.OnBattle(new[] { sanaki }, new[] { enemy }) == null,
                "Sanaki attempted a reflection attack");
        });
        Run("Ohime is an unconditional battle-damage reflector", () =>
        {
            Fixture f = new Fixture();
            ClientCard ohime = f.Add(Ohime, CardLocation.MonsterZone);
            ClientCard enemy = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            BattlePhaseAction action = f.Executor.OnBattle(new[] { ohime }, new[] { enemy });
            Require(action != null && action.Action == BattlePhaseAction.BattleAction.Attack,
                "Ohime did not attack the reflected-damage target");
        });
        Run("Ha-Re reflects only while equipped", () =>
        {
            Fixture f = new Fixture();
            ClientCard hare = f.Add(HaRe, CardLocation.MonsterZone);
            ClientCard enemy = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(f.Executor.OnBattle(new[] { hare }, new[] { enemy }) == null,
                "Unequipped Ha-Re attempted a reflection attack");
            ClientCard equip = f.Add(DoubleEdgedSword, CardLocation.SpellZone);
            equip.SetEquipTarget(hare);
            BattlePhaseAction action = f.Executor.OnBattle(new[] { hare }, new[] { enemy });
            Require(action != null && action.Action == BattlePhaseAction.BattleAction.Attack,
                "Equipped Ha-Re failed to attack");
        });
        Run("Double-Edged Sword targets the strongest opponent monster", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(DoubleEdgedSword, CardLocation.Hand));
            ClientCard low = f.Add(HuLi, CardLocation.MonsterZone, 1);
            ClientCard high = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            IsCard(f.Select(HintMsg.Target, 1, 1, low, high), BlueEyes);
        });
        Run("Diviner sends Arc Light on an empty board", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(Diviner, CardLocation.MonsterZone));
            IsCard(f.Select(HintMsg.ToGrave, 1, 1, Card(Ntss, CardLocation.Extra),
                Card(ArcLight, CardLocation.Extra)), ArcLight);
        });
        Run("Arc Light searches Ohime", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(ArcLight, CardLocation.Grave));
            IsCard(f.Select(HintMsg.AddToHand, 1, 1, Card(Ohime, CardLocation.Deck)), Ohime);
        });
        Run("Ohime searches Noble Twins with Diviner on the field", () =>
        {
            Fixture f = new Fixture();
            f.Add(Diviner, CardLocation.MonsterZone);
            f.Resolve(f.Add(Ohime, CardLocation.Hand));
            IsCard(f.Select(HintMsg.AddToHand, 1, 1,
                Card(WaterArabesque, CardLocation.Deck), Card(NobleTwins, CardLocation.Deck)), NobleTwins);
        });
        Run("Noble Twins preserves the Fire Dance revival route", () =>
        {
            Fixture f = new Fixture();
            f.Add(Diviner, CardLocation.MonsterZone);
            f.Resolve(f.Add(NobleTwins, CardLocation.SpellZone));
            IsCard(f.Select(HintMsg.ToGrave, 1, 1, Card(HuLi, CardLocation.Deck),
                Card(GreatCeremony, CardLocation.Deck)), HuLi);
            IsCard(f.Select(HintMsg.Set, 1, 1, Card(WaterArabesque, CardLocation.Deck),
                Card(GreatCeremony, CardLocation.Deck)), WaterArabesque);
        });
        Run("Sanaki recruits Ha-Re and returns Water Arabesque", () =>
        {
            Fixture f = new Fixture();
            ClientCard sanaki = f.Add(Sanaki, CardLocation.MonsterZone);
            f.Resolve(sanaki);
            IsCard(f.Select(HintMsg.SpSummon, 1, 1, Card(HaRe, CardLocation.Deck),
                Card(HuLi, CardLocation.Deck), Card(Nini, CardLocation.Deck)), HaRe);
            ClientCard water = f.Add(WaterArabesque, CardLocation.SpellZone);
            water.SetEquipTarget(sanaki);
            IsCard(f.Select(HintMsg.ReturnToHand, 1, 1, water, sanaki), WaterArabesque);
        });
        Run("Ha-Re searches Fire Dance when Hu-Li is in the graveyard", () =>
        {
            Fixture f = new Fixture();
            f.Add(HuLi, CardLocation.Grave);
            f.Resolve(f.Add(HaRe, CardLocation.MonsterZone));
            IsCard(f.Select(HintMsg.AddToHand, 1, 1, Card(FireDance, CardLocation.Deck),
                Card(Ring, CardLocation.Deck), Card(WaterArabesque, CardLocation.Deck)), FireDance);
        });
        Run("Fire Dance prioritizes Hu-Li to restore protection", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(FireDance, CardLocation.SpellZone));
            IsCard(f.Select(HintMsg.SpSummon, 1, 1, f.Add(HaRe, CardLocation.Grave),
                f.Add(HuLi, CardLocation.Grave)), HuLi);
        });
        Run("Hu-Li searches Spiritwalk before Rivalry", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(HuLi, CardLocation.MonsterZone));
            IsCard(f.Select(HintMsg.AddToHand, 1, 1, Card(Rivalry, CardLocation.Deck),
                Card(Spiritwalk, CardLocation.Deck), Card(Promise, CardLocation.Deck)), Spiritwalk);
        });
        Run("Nadir chooses Garura for draw and Maximus access on an empty board", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(Nadir, CardLocation.SpellZone));
            IsCard(f.Select(HintMsg.ToGrave, 1, 1, Card(Garura, CardLocation.Extra),
                Card(Ntss, CardLocation.Extra)), Garura);
        });
        Run("Updated deck contains Diviner and Nadir packages", () =>
        {
            Require(MainDeck.Count(id => id == Diviner) == 3 &&
                MainDeck.Count(id => id == Nadir) == 3 && MainDeck.Count(id => id == Maximus) == 1 &&
                ExtraDeck.Contains(ArcLight), "New deck package drifted");
        });
        Run("Do not turn two Uzuhime into Little Knight to remove backrow", () =>
        {
            Fixture f = new Fixture();
            f.Add(Uzuhime, CardLocation.MonsterZone);
            f.Add(Uzuhime, CardLocation.MonsterZone);
            f.Add(53174748, CardLocation.SpellZone, 1);
            MainPhaseAction action = f.OfferSpecial(Card(29301450, CardLocation.Extra));
            Require(action.Action != MainPhaseAction.MainAction.SpSummon,
                "Two reflectors were sacrificed to make S:P");
        });
        Run("Do not convert equipped Hu-Li and Ha-Re into Uzuhime", () =>
        {
            Fixture f = new Fixture();
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            ClientCard hare = f.Add(HaRe, CardLocation.MonsterZone);
            f.Add(FireDance, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(hare);
            MainPhaseAction action = f.OfferSpecial(Card(Uzuhime, CardLocation.Extra));
            Require(action.Action != MainPhaseAction.MainAction.SpSummon,
                "Hu-Li protection and two equips were sacrificed");
        });
        Run("Do not convert equipped Hu-Li and Sanaki to Phoenix for a set card", () =>
        {
            Fixture f = new Fixture();
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            ClientCard sanaki = f.Add(Sanaki, CardLocation.MonsterZone);
            f.Add(FireDance, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(57736667, CardLocation.SpellZone).SetEquipTarget(sanaki);
            f.Add(14558127, CardLocation.Hand);
            f.Add(53174748, CardLocation.SpellZone, 1);
            MainPhaseAction action = f.OfferSpecial(Card(2857636, CardLocation.Extra));
            Require(action.Action != MainPhaseAction.MainAction.SpSummon,
                "Protected board and Ash were sacrificed");
        });
        Run("Do not replace an existing Uzuhime with unnecessary second copy", () =>
        {
            Fixture f = new Fixture();
            f.Add(Uzuhime, CardLocation.MonsterZone);
            f.Add(Sanaki, CardLocation.MonsterZone);
            f.Add(HaRe, CardLocation.MonsterZone);
            MainPhaseAction action = f.OfferSpecial(Card(Uzuhime, CardLocation.Extra));
            Require(action.Action != MainPhaseAction.MainAction.SpSummon, "Redundant Xyz was chosen");
        });
        Run("Unknown Sanaki equip trigger is accepted without stale idle planning", () =>
        {
            Fixture f = new Fixture();
            ClientCard sanaki = f.Add(Sanaki, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(sanaki);
            Require(f.AI.OnSelectEffectYn(sanaki, -1), "Sanaki recruit trigger rejected");
        });
        Run("Unknown Uzuhime summon trigger is accepted", () =>
        {
            Fixture f = new Fixture();
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            Require(f.AI.OnSelectEffectYn(uzu, -1), "Uzuhime search trigger rejected");
        });
        Run("Guide Xyz materials preserve Hu-Li when Sanaki and Ha-Re are available", () =>
        {
            Fixture f = new Fixture();
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            ClientCard sanaki = f.Add(Sanaki, CardLocation.MonsterZone);
            ClientCard hare = f.Add(HaRe, CardLocation.MonsterZone);
            f.Add(FireDance, CardLocation.SpellZone).SetEquipTarget(huli);
            IList<ClientCard> materials = f.Executor.OnSelectXyzMaterial(
                new[] { huli, sanaki, hare }, 2, 2);
            Require(materials.Count == 2 && !materials.Contains(huli), "Hu-Li selected as material");
        });
        Run("Hold 0-ATK Uzuhime instead of attacking directly", () =>
        {
            Fixture f = new Fixture();
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            uzu.CanDirectAttack = true;
            f.Duel.BattlePhase.CanMainPhaseTwo = true;
            var action = f.Executor.OnBattle(new[] { uzu }, new ClientCard[0]);
            Require(action != null && action.Action == BattlePhaseAction.BattleAction.ToMainPhaseTwo,
                "Pointless direct attack was not skipped");
        });
        Run("Mayowashidori preserves Scrap Dragon even with enemy backrow", () =>
        {
            Fixture f = new Fixture();
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            f.Add(Ohime, CardLocation.MonsterZone);
            ClientCard dance = f.Add(57736667, CardLocation.SpellZone);
            dance.SetEquipTarget(uzu);
            f.Add(76774528, CardLocation.MonsterZone, 1);
            f.Add(53174748, CardLocation.SpellZone, 1);
            Require(!f.AI.OnSelectEffectYn(dance, 0),
                "Mayowashidori removed the remaining reflection target");
        });
        Run("Mayowashidori preserves target after Uzuhime has no overlays", () =>
        {
            Fixture f = new Fixture();
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            f.Add(Ohime, CardLocation.MonsterZone);
            ClientCard dance = f.Add(57736667, CardLocation.SpellZone);
            dance.SetEquipTarget(uzu);
            f.Add(76774528, CardLocation.MonsterZone, 1);
            Require(!f.AI.OnSelectEffectYn(dance, -1),
                "Last detach incorrectly allowed bounce before other attackers");
        });
        Run("Mayowashidori remains usable for opponent-turn removal", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Player = 1;
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard dance = f.Add(57736667, CardLocation.SpellZone);
            dance.SetEquipTarget(uzu);
            f.Add(76774528, CardLocation.MonsterZone, 1);
            Require(f.AI.OnSelectEffectYn(dance, 0), "Opponent-turn bounce was disabled");
        });
        Run("Sanaki frees redundant Water instead of Fire Dance with full spell zones", () =>
        {
            Fixture f = new Fixture();
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard ohime = f.Add(Ohime, CardLocation.MonsterZone);
            ClientCard sanaki = f.Add(Sanaki, CardLocation.MonsterZone);
            ClientCard fire = f.Add(FireDance, CardLocation.SpellZone);
            fire.SetEquipTarget(huli);
            ClientCard dance = f.Add(57736667, CardLocation.SpellZone);
            dance.SetEquipTarget(uzu);
            ClientCard water = f.Add(WaterArabesque, CardLocation.SpellZone);
            water.SetEquipTarget(ohime);
            ClientCard water2 = f.Add(WaterArabesque, CardLocation.SpellZone);
            water2.SetEquipTarget(sanaki);
            f.Add(Spiritwalk, CardLocation.SpellZone);
            f.Resolve(sanaki);
            IsCard(f.Select(HintMsg.ReturnToHand, 1, 1, fire, dance, water, water2), WaterArabesque);
        });
        Run("Ha-Re still searches Fire Dance for the opening Hu-Li revival", () =>
        {
            Fixture f = new Fixture();
            f.Add(HuLi, CardLocation.Grave);
            ClientCard hare = f.Add(HaRe, CardLocation.MonsterZone);
            f.Resolve(hare);
            IsCard(f.Select(HintMsg.AddToHand, 1, 1,
                Card(DoubleEdgedSword, CardLocation.Deck),
                Card(FireDance, CardLocation.Deck)), FireDance);
        });
        Run("Uzuhime banks Double-Edged Sword on turn one after Fire Dance is secured", () =>
        {
            Fixture f = new Fixture();
            f.Add(HuLi, CardLocation.Grave);
            f.Add(FireDance, CardLocation.Hand);
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            f.Resolve(uzu);
            IsCard(f.Select(HintMsg.AddToHand, 1, 1,
                Card(57736667, CardLocation.Deck), Card(Ring, CardLocation.Deck),
                Card(DoubleEdgedSword, CardLocation.Deck)), DoubleEdgedSword);
        });
        Run("Uzuhime recovers Sword from GY when not already available", () =>
        {
            Fixture f = new Fixture();
            f.Add(HuLi, CardLocation.MonsterZone);
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard sword = f.Add(DoubleEdgedSword, CardLocation.Grave);
            f.Resolve(uzu);
            IsCard(f.Select(HintMsg.AddToHand, 1, 1,
                Card(57736667, CardLocation.Deck), sword), DoubleEdgedSword);
        });
        Run("Extra Deck contains all three Uzuhime copies", () =>
        {
            Require(ExtraDeck.Count(id => id == Uzuhime) == 3, "Uzuhime count drifted from the supplied deck");
        });
    }

    private static string Hash(string path)
    {
        using (SHA256 sha = SHA256.Create())
        using (FileStream stream = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    public static int Main(string[] args)
    {
        if (args.Length != 3 || ExecutorClass == null)
            return 2;
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        typeof(Executor).Assembly.GetType("WindBot.Program").GetField("Rand", Flags)
            .SetValue(null, new Random(20261116));
        bool extra = false;
        foreach (string raw in File.ReadAllLines(args[1]))
        {
            string line = raw.Trim();
            if (line == "#extra")
            {
                extra = true;
                continue;
            }
            if (line == "!side")
                break;
            int id;
            if (int.TryParse(line, out id))
                (extra ? ExtraDeck : MainDeck).Add(id);
        }
        Run("Supplied deck has 40 Main and 15 Extra cards", () =>
        {
            Require(MainDeck.Count == 40 && ExtraDeck.Count == 15,
                "Observed " + MainDeck.Count + " Main and " + ExtraDeck.Count + " Extra cards");
        });
        Effects();
        Dictionary<string, object> report = new Dictionary<string, object>
        {
            { "format", "mikanko-focused-checks-v5" },
            { "evidence", "Synthetic legal-offer, dispatcher, battle and prompt fixtures; no Lua execution or duel-strength claim." },
            { "executableSha256", Hash(typeof(Executor).Assembly.Location) },
            { "databaseSha256", Hash(args[0]) },
            { "deckSha256", Hash(args[1]) },
            { "harnessSha256", Hash(Assembly.GetExecutingAssembly().Location) },
            { "passed", Results.All(item => (bool)item["passed"]) },
            { "checks", Results }
        };
        File.WriteAllText(args[2], new JavaScriptSerializer().Serialize(report));
        return Results.All(item => (bool)item["passed"]) ? 0 : 1;
    }
}
