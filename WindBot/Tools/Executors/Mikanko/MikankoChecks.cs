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
    private const int PhoenixEnforcer = 60461804, HiddenArmory = 52105192, Rondo = 79912449;
    private const int Diviner = 92919429, ArcLight = 79606837, Ntss = 80532587;
    private const int Nadir = 1984618, Maximus = 95679145, Garura = 11765832;
    private const int Spiritwalk = 53174748, Promise = 42705243, Ring = 40678060, Nini = 54862960;
    private static readonly Type ExecutorClass = typeof(Executor).Assembly.GetType("WindBot.Game.AI.Decks.MikankoExecutor");
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static readonly AIUtil Util = new AIUtil(new Duel());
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
            Duel.BattlePhase = new BattlePhase();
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
            else if (location == CardLocation.Removed)
                field.Banished.Add(card);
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

        internal void Resolve(ClientCard source, int description = 0)
        {
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.CurrentChain.Add(source);
            Duel.CurrentChainInfo.Add(new ChainInfo(source, source.Controller, description));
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

        internal void Move(ClientCard card, CardLocation destination)
        {
            Bot.Hand.Remove(card);
            Bot.Graveyard.Remove(card);
            for (int i = 0; i < Bot.MonsterZone.Length; i++)
                if (Bot.MonsterZone[i] == card) Bot.MonsterZone[i] = null;
            for (int i = 0; i < Bot.SpellZone.Length; i++)
                if (Bot.SpellZone[i] == card) Bot.SpellZone[i] = null;
            card.ClearEquipRelations();
            card.Location = destination;
            if (destination == CardLocation.Hand) Bot.Hand.Add(card);
            if (destination == CardLocation.Grave) Bot.Graveyard.Add(card);
            if (destination == CardLocation.MonsterZone)
            {
                card.Sequence = Array.FindIndex(Bot.MonsterZone, c => c == null);
                Bot.MonsterZone[card.Sequence] = card;
            }
            if (destination == CardLocation.SpellZone)
            {
                card.Sequence = Array.FindIndex(Bot.SpellZone, c => c == null);
                Bot.SpellZone[card.Sequence] = card;
            }
        }

        internal int Score(string method, ClientCard card, int? desc = null, MainPhase main = null)
        {
            Duel.MainPhase = main ?? new MainPhase { CanEndPhase = true, CanBattlePhase = false };
            object[] args = desc.HasValue ? new object[] { card, desc.Value, null } :
                new object[] { card, null };
            return (int)ExecutorClass.GetMethod(method, Flags).Invoke(Executor, args);
        }

        internal MainPhaseAction OfferSpecial(ClientCard card)
        {
            MainPhase main = new MainPhase { CanEndPhase = true, CanBattlePhase = false };
            main.SpecialSummonableCards.Add(card);
            Duel.MainPhase = main;
            return AI.OnSelectIdleCmd(main);
        }

        internal ClientCard ChooseActivation(params ClientCard[] offered)
        {
            var main = new MainPhase { CanEndPhase = true };
            for (int i = 0; i < offered.Length; i++)
            {
                ClientCard card = offered[i];
                int desc = card.Id == Ohime || card.Id == NobleTwins || card.Id == GreatCeremony ?
                    Util.GetStringId(card.Id, 0) : 0;
                main.ActivableIndexes.Add(main.ActivableCards.Count);
                main.ActivableCards.Add(card);
                main.ActivableDescs.Add(desc);
            }
            Duel.MainPhase = main;
            MainPhaseAction result = AI.OnSelectIdleCmd(main);
            Require(result.Action == MainPhaseAction.MainAction.Activate ||
                result.Action == MainPhaseAction.MainAction.ToEndPhase, "Unexpected action " + result.Action);
            ClientCard chosen = result.Action == MainPhaseAction.MainAction.Activate ? offered[result.Index] : null;
            Console.WriteLine("TRACE Main1 " + (chosen == null ? "pass" : chosen.Name));
            return chosen;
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
        Run("Ohime discards spare Great Ceremony for graveyard value after Ohime is established", () =>
        {
            Fixture f = new Fixture();
            f.Add(Ohime, CardLocation.MonsterZone);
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
            f.Duel.Phase = DuelPhase.BattleStart;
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
            f.Duel.Phase = DuelPhase.BattleStart;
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
            f.Duel.Phase = DuelPhase.BattleStart;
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
        Run("Konami one-card Noble route reaches Hu-Li plus Uzuhime with Sword", () =>
        {
            Fixture f = new Fixture();
            ClientCard noble = f.Add(NobleTwins, CardLocation.Hand);
            Require(f.Score("ScoreActivation", noble, Util.GetStringId(NobleTwins, 0)) > 0,
                "Noble alone not recognized as starter");
            f.Move(noble, CardLocation.SpellZone);
            f.Resolve(noble);
            IsCard(f.Select(HintMsg.ToGrave, 1, 1, Card(HaRe, CardLocation.Deck),
                Card(HuLi, CardLocation.Deck), Card(Sanaki, CardLocation.Deck)), HaRe);
            ClientCard hare = f.Add(HaRe, CardLocation.Grave);
            IsCard(f.Select(HintMsg.Set, 1, 1, Card(FireDance, CardLocation.Deck),
                Card(WaterArabesque, CardLocation.Deck)), FireDance);
            ClientCard fire = f.Add(FireDance, CardLocation.SpellZone);
            f.Move(noble, CardLocation.Grave);
            Require(f.Score("ScoreActivation", fire, Util.GetStringId(FireDance, 0)) > 0,
                "Fire Dance not used");
            f.Resolve(fire);
            IsCard(f.Select(HintMsg.SpSummon, 1, 1, hare), HaRe);
            f.Move(hare, CardLocation.MonsterZone);
            fire.SetEquipTarget(hare);
            Require(f.AI.OnSelectEffectYn(hare, -1), "Ha-Re trigger rejected");
            f.Resolve(hare);
            IsCard(f.Select(HintMsg.AddToHand, 1, 1, Card(WaterArabesque, CardLocation.Deck),
                Card(FireDance, CardLocation.Deck)), WaterArabesque);
            ClientCard water = f.Add(WaterArabesque, CardLocation.Hand);
            Require(f.Score("ScoreActivation", water, 0) > 0, "Water not used on equipped Ha-Re");
            f.Move(water, CardLocation.SpellZone);
            f.Resolve(water);
            IsCard(f.Select(HintMsg.Equip, 1, 1, hare), HaRe);
            water.SetEquipTarget(hare);
            Require(f.Score("ScoreActivation", water, 0) > 0, "Water ignition rejected");
            IsCard(f.Select(HintMsg.SpSummon, 1, 1, Card(Sanaki, CardLocation.Deck),
                Card(HuLi, CardLocation.Deck)), Sanaki);
            ClientCard sanaki = f.Add(Sanaki, CardLocation.MonsterZone);
            f.Move(hare, CardLocation.Hand);
            f.Move(fire, CardLocation.Grave);
            water.SetEquipTarget(sanaki);
            Require(f.AI.OnSelectEffectYn(sanaki, -1), "Sanaki recruit rejected");
            f.Resolve(sanaki);
            IsCard(f.Select(HintMsg.SpSummon, 1, 1, Card(HuLi, CardLocation.Deck),
                Card(Nini, CardLocation.Deck)), HuLi);
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            Require(f.Score("ScoreActivation", sanaki, Util.GetStringId(Sanaki, 0)) > 0,
                "Sanaki Water recycle rejected");
            IsCard(f.Select(HintMsg.ReturnToHand, 1, 1, water, sanaki), WaterArabesque);
            f.Move(water, CardLocation.Hand);
            Require(f.Score("ScoreActivation", water, 0) > 0, "Water not re-equipped to Hu-Li");
            f.Move(water, CardLocation.SpellZone);
            f.Resolve(water);
            IsCard(f.Select(HintMsg.Equip, 1, 1, sanaki, huli), HuLi);
            water.SetEquipTarget(huli);
            Require(f.AI.OnSelectEffectYn(huli, -1), "Hu-Li trigger rejected");
            f.Resolve(huli);
            IsCard(f.Select(HintMsg.AddToHand, 1, 1, Card(Spiritwalk, CardLocation.Deck),
                Card(Promise, CardLocation.Deck)), Spiritwalk);
            Require(f.Score("ScoreNormalSummon", hare) > 0, "Returned Ha-Re not Normal Summoned");
            f.Move(hare, CardLocation.MonsterZone);
            Require(f.Score("ScoreSpecialSummon", Card(Uzuhime, CardLocation.Extra)) > 0,
                "Guide Xyz route rejected");
            IList<ClientCard> material = f.Executor.OnSelectXyzMaterial(new[] { hare, sanaki, huli }, 2, 2);
            Require(material.Contains(hare) && material.Contains(sanaki), "Protected Hu-Li selected");
            f.Move(hare, CardLocation.Overlay);
            f.Move(sanaki, CardLocation.Overlay);
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            f.Resolve(uzu);
            IsCard(f.Select(HintMsg.AddToHand, 1, 1, Card(DoubleEdgedSword, CardLocation.Deck),
                Card(57736667, CardLocation.Deck)), DoubleEdgedSword);
        });
        Run("Ohime recognizes Noble as a standalone starter", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(Ohime, CardLocation.Hand));
            IsCard(f.Select(HintMsg.AddToHand, 1, 1, Card(NobleTwins, CardLocation.Deck),
                Card(WaterArabesque, CardLocation.Deck)), NobleTwins);
        });
        Run("Sanaki independently activates recruit and GY equip in the same turn", () =>
        {
            Fixture f = new Fixture();
            ClientCard sanaki = f.Add(Sanaki, CardLocation.MonsterZone);
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(sanaki);
            Require(f.AI.OnSelectEffectYn(sanaki, -1), "Sanaki field trigger rejected");
            f.Move(sanaki, CardLocation.Grave);
            Require(f.AI.OnSelectEffectYn(sanaki, -1), "Independent Sanaki GY trigger rejected");
        });
        Run("Sanaki equips even a used Hu-Li when it has no equip", () =>
        {
            Fixture f = new Fixture();
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            ClientCard sanaki = f.Add(Sanaki, CardLocation.Grave);
            Require(f.AI.OnSelectEffectYn(huli, -1), "Hu-Li trigger rejected");
            Require(f.AI.OnSelectEffectYn(sanaki, -1), "Sanaki refused to restore Hu-Li reflection");
        });
        Run("Noble GY offers Ohime and detaches Sanaki before Ha-Re", () =>
        {
            Fixture f = new Fixture();
            ClientCard noble = f.Add(NobleTwins, CardLocation.Grave);
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            uzu.RawOverlays.Add(Sanaki);
            uzu.RawOverlays.Add(HaRe);
            Require(f.Score("ScoreActivation", noble, Util.GetStringId(NobleTwins, 1)) > 0,
                "Noble GY follow-up refused");
            f.Resolve(noble);
            IsCard(f.Select(HintMsg.RemoveXyz, 1, 1, Card(HaRe, CardLocation.Overlay),
                Card(Sanaki, CardLocation.Overlay)), Sanaki);
            IsCard(f.Select(HintMsg.SpSummon, 1, 1, Card(Ohime, CardLocation.Deck)), Ohime);
        });
        Run("Resolved Nadir changes planning to main-deck recovery", () =>
        {
            Fixture f = new Fixture();
            ClientCard nadir = f.Add(Nadir, CardLocation.SpellZone);
            f.Resolve(nadir);
            f.Executor.OnChainSolved(1);
            Require((bool)ExecutorClass.GetField("_extraDeckLocked", Flags).GetValue(f.Executor),
                "Nadir resolution did not record Extra Deck lock");
            f.Executor.OnNewTurn();
            Require(!(bool)ExecutorClass.GetField("_extraDeckLocked", Flags).GetValue(f.Executor),
                "Lock incorrectly survived end of turn");
        });
        Run("Negated Nadir does not create Extra Deck lock", () =>
        {
            Fixture f = new Fixture();
            f.Resolve(f.Add(Nadir, CardLocation.SpellZone));
            f.Duel.NegatedChainIndexList.Add(1);
            f.Executor.OnChainSolved(1);
            Require(!(bool)ExecutorClass.GetField("_extraDeckLocked", Flags).GetValue(f.Executor),
                "Negated Nadir created a phantom lock");
        });
        Run("Blue-Eyes replay Turn 1: Diviner is held after Arc Light is spent", () =>
        {
            Fixture f = new Fixture();
            foreach (ClientCard extra in f.Bot.ExtraDeck.Where(c => c.Id == ArcLight).ToList())
                f.Bot.ExtraDeck.Remove(extra);
            f.Resolve(f.Add(Nadir, CardLocation.SpellZone));
            f.Executor.OnChainSolved(1);
            ClientCard diviner = f.Add(Diviner, CardLocation.Hand);
            ClientCard ohime = f.Add(Ohime, CardLocation.Hand);
            ClientCard ceremony = f.Add(GreatCeremony, CardLocation.Hand);
            f.Resolve(ohime);
            Require(f.Score("ScoreNormalSummon", diviner) == 0, "Diviner wasted Normal Summon");
            IsCard(f.Select(HintMsg.Discard, 1, 1, diviner, ceremony), Diviner);
            Require(f.Score("ScoreActivation", ceremony, Util.GetStringId(GreatCeremony, 0)) > 0,
                "Locked route refused a live Ohime summon");
        });
        Run("Diviner still summons for N'tss when a real enemy target exists", () =>
        {
            Fixture f = new Fixture();
            foreach (ClientCard extra in f.Bot.ExtraDeck.Where(c => c.Id == ArcLight).ToList())
                f.Bot.ExtraDeck.Remove(extra);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(f.Score("ScoreNormalSummon", f.Add(Diviner, CardLocation.Hand)) > 0,
                "Useful N'tss removal route was lost");
        });
        Run("Do not fill final zone while Spiritwalk is set", () =>
        {
            Fixture f = new Fixture();
            f.Add(Spiritwalk, CardLocation.SpellZone);
            f.Add(WaterArabesque, CardLocation.SpellZone);
            f.Add(FireDance, CardLocation.SpellZone);
            f.Add(57736667, CardLocation.SpellZone);
            Require(f.Score("ScoreSet", f.Add(Promise, CardLocation.Hand)) == 0,
                "Promise disabled Spiritwalk by consuming the last zone");
        });
        Run("Mayowashidori equips unequipped Hu-Li instead of stacking on Ha-Re", () =>
        {
            Fixture f = new Fixture();
            ClientCard hare = f.Add(HaRe, CardLocation.MonsterZone);
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(hare);
            f.Resolve(f.Add(57736667, CardLocation.SpellZone));
            IsCard(f.Select(HintMsg.Equip, 1, 1, hare, huli), HuLi);
        });
        Run("Emergency TY-PHON is considered against a threatening board with no reflector", () =>
        {
            Fixture f = new Fixture();
            f.Add(Diviner, CardLocation.MonsterZone);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Duel.Phase = DuelPhase.Main2;
            Require(f.Score("ScoreSpecialSummon", Card(93039339, CardLocation.Extra)) > 0,
                "Emergency TY-PHON declined despite unprotected board");
        });
        Run("Zexal brick: Sword alone enables Ni-Ni instead of passing empty", () =>
        {
            Fixture f = new Fixture();
            ClientCard nini = f.Add(Nini, CardLocation.Hand);
            ClientCard sword = f.Add(DoubleEdgedSword, CardLocation.Hand);
            f.Add(79912449, CardLocation.Hand);
            Require(f.Score("ScoreNormalSummon", nini) > 0, "Ni-Ni starter was rejected");
            f.Move(nini, CardLocation.MonsterZone);
            Require(f.Score("ScoreActivation", sword, 0) > 0, "Sword-only setup rejected");
            f.Resolve(sword);
            IsCard(f.Select(HintMsg.Equip, 1, 1, nini), Nini);
        });
        Run("Zexal Turn 3: Water and Sword prevent premature TY-PHON and Nadir", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 3;
            f.Duel.Fields[0].LifePoints = 2000;
            f.Duel.Fields[1].LifePoints = 4000;
            ClientCard nini = f.Add(Nini, CardLocation.MonsterZone);
            ClientCard water = f.Add(WaterArabesque, CardLocation.Hand);
            f.Add(DoubleEdgedSword, CardLocation.Hand);
            ClientCard nadir = f.Add(Nadir, CardLocation.Hand);
            ClientCard enemy = f.Add(56832966, CardLocation.MonsterZone, 1);
            Set(enemy, "Attack", 3500);
            ClientCard other = f.Add(56832966, CardLocation.MonsterZone, 1);
            Set(other, "Attack", 2500);
            MainPhase main = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(water);
            main.ActivableDescs.Add(0);
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(nadir);
            main.ActivableDescs.Add(0);
            Require(f.Score("ScoreSpecialSummon", Card(93039339, CardLocation.Extra), null, main) == 0,
                "TY-PHON blocks the Water/Sword route");
            Require(f.Score("ScoreActivation", nadir, 0, main) == 0, "Nadir blocks the active route");
            Require(f.Score("ScoreActivation", water, 0, main) > 0, "Water rejected");
            f.Resolve(water);
            IsCard(f.Select(HintMsg.Equip, 1, 1, enemy, other, nini), Nini);
        });
        Run("Water preserves the only opposing lethal target before reflection is established", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Fields[1].LifePoints = 4000;
            ClientCard nini = f.Add(Nini, CardLocation.MonsterZone);
            ClientCard enemy = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            ClientCard water = f.Add(WaterArabesque, CardLocation.Hand);
            f.Add(DoubleEdgedSword, CardLocation.Hand);
            f.Duel.MainPhase = new MainPhase { CanBattlePhase = true };
            f.Resolve(water);
            IsCard(f.Select(HintMsg.Equip, 1, 1, enemy, nini), Nini);
        });
        Run("TY-PHON confirmed alternate summon prevents further summon attempts", () =>
        {
            Fixture f = new Fixture();
            ClientCard typhon = f.Add(93039339, CardLocation.MonsterZone);
            ExecutorClass.GetField("_tyPhonSummonPending", Flags).SetValue(f.Executor, true);
            f.Executor.OnSpSummoned();
            Require((bool)ExecutorClass.GetField("_allSummonsLocked", Flags).GetValue(f.Executor), "Summon lock missing");
            ClientCard water = f.Add(WaterArabesque, CardLocation.Hand);
            Require(f.Score("ScoreActivation", water, 0) > 0, "Useful TY-PHON protection rejected");
            f.Move(water, CardLocation.SpellZone);
            water.SetEquipTarget(typhon);
            Require(f.Score("ScoreActivation", water, 0) == 0, "Water ignition offered under summon lock");
            Require(f.Score("ScoreNormalSummon", f.Add(HaRe, CardLocation.Hand)) == 0, "Normal summon under lock");
            Require(f.Score("ScoreSpecialSummon", Card(Uzuhime, CardLocation.Extra)) == 0, "Xyz under lock");
            f.Executor.OnNewTurn();
            Require(!(bool)ExecutorClass.GetField("_allSummonsLocked", Flags).GetValue(f.Executor),
                "TY-PHON lock survived turn change");
        });
        Run("Fire Dance revives the same Sanaki from GY before spending hand copy", () =>
        {
            Fixture f = new Fixture();
            ClientCard handSanaki = f.Add(Sanaki, CardLocation.Hand);
            ClientCard graveSanaki = f.Add(Sanaki, CardLocation.Grave);
            f.Resolve(f.Add(FireDance, CardLocation.SpellZone));
            IList<ClientCard> chosen = f.Select(HintMsg.SpSummon, 1, 1, handSanaki, graveSanaki);
            Require(chosen[0] == graveSanaki, "Wasted the duplicate from hand");
        });
        Run("Empty board: Sword on Uzuhime gives 12000 projected direct damage", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 4;
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            uzu.RawOverlays.Add(Sanaki);
            uzu.RawOverlays.Add(HaRe);
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            ClientCard sword = f.Add(DoubleEdgedSword, CardLocation.Hand);
            MainPhase main = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
            Require(f.Score("ScoreActivation", sword, 0, main) > 12000, "Direct lethal not recognized");
            f.Resolve(sword);
            IsCard(f.Select(HintMsg.Equip, 1, 1, huli, uzu), Uzuhime);
            f.Move(sword, CardLocation.SpellZone);
            sword.SetEquipTarget(uzu);
            Set(uzu, "Attack", 2000);
            Require((int)ExecutorClass.GetMethod("DirectDamage", Flags).Invoke(f.Executor, null) == 12000,
                "Direct Sword damage or attack count incorrect");
            uzu.RawOverlays.RemoveAt(0);
            Require((int)ExecutorClass.GetMethod("DirectDamage", Flags).Invoke(f.Executor, null) == 8000,
                "Remaining material count not reflected");
        });
        Run("Uzuhime accepts repeat direct attack with one material", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 4;
            f.Duel.Phase = DuelPhase.BattleStart;
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard sword = f.Add(DoubleEdgedSword, CardLocation.SpellZone);
            sword.SetEquipTarget(uzu);
            Set(uzu, "Attack", 2000);
            uzu.RawOverlays.Add(Sanaki);
            uzu.CanDirectAttack = true;
            Require(f.AI.OnSelectEffectYn(uzu, Util.GetStringId(Uzuhime, 2)),
                "Direct repeat attack was rejected on an empty field");
        });
        Run("Going first: keep Sword in hand on empty field with Uzuhime", () =>
        {
            Fixture f = new Fixture();
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            uzu.RawOverlays.Add(Sanaki);
            ClientCard sword = f.Add(DoubleEdgedSword, CardLocation.Hand);
            Require(f.Score("ScoreActivation", sword, 0) == 0, "Spent Sword with no battle window");
        });
        Run("Blue-Eyes empty board: Fire Dance extends protected Hu-Li into direct OTK", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 2;
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(Sanaki, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(HaRe, CardLocation.Hand);
            ClientCard fire = f.Add(FireDance, CardLocation.Hand);
            MainPhase main = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
            Require(f.Score("ScoreActivation", fire, Util.GetStringId(FireDance, 0), main) > 0,
                "Protected board stopped a reachable direct OTK");
        });
        Run("Mathmech replay Turn 3: resolved Threatening Roar preserves Sword", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 3;
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            uzu.RawOverlays.Add(Sanaki);
            uzu.RawOverlays.Add(HaRe);
            ClientCard enemy = f.Add(85692042, CardLocation.MonsterZone, 1);
            Set(enemy, "Attack", 2000);
            ClientCard roar = f.Add(36361633, CardLocation.SpellZone, 1);
            f.Resolve(roar);
            f.Executor.OnChainSolved(1);
            ClientCard sword = f.Add(DoubleEdgedSword, CardLocation.Hand);
            MainPhase main = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
            Require(f.Score("ScoreActivation", sword, 0, main) == 0,
                "Wasted Sword when attacks were prohibited");
            Require(!(bool)ExecutorClass.GetMethod("EnterBattlePhase", Flags).Invoke(f.Executor, null),
                "Attempted to battle after Threatening Roar");
            Require((int)ExecutorClass.GetMethod("EstimatedReflectionDamage", Flags).Invoke(f.Executor, null) == 0,
                "Phantom lethal under attack lock");
            f.Executor.OnNewTurn();
            Require(!(bool)ExecutorClass.GetField("_attacksBlocked", Flags).GetValue(f.Executor),
                "Attack prohibition survived turn change");
        });
        Run("Negated Threatening Roar does not prevent a legal Sword finish", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 3;
            f.Add(Uzuhime, CardLocation.MonsterZone);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Resolve(f.Add(36361633, CardLocation.SpellZone, 1));
            f.Duel.NegatedChainIndexList.Add(1);
            f.Executor.OnChainSolved(1);
            MainPhase main = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
            Require(f.Score("ScoreActivation", f.Add(DoubleEdgedSword, CardLocation.Hand), 0, main) > 0,
                "Negated Roar blocked Sword");
        });
        Run("Mathmech replay Turn 5: complete Diviner Sword recovery before battle", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 5;
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            uzu.RawOverlays.Add(Sanaki);
            uzu.RawOverlays.Add(HaRe);
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(Promise, CardLocation.SpellZone);
            f.Add(Ring, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(85692042, CardLocation.SpellZone, 1);
            ClientCard enemy = f.Add(85692042, CardLocation.MonsterZone, 1);
            Set(enemy, "Attack", 2000);
            f.Add(DoubleEdgedSword, CardLocation.Grave);
            f.Add(GreatCeremony, CardLocation.Hand);
            ClientCard diviner = f.Add(Diviner, CardLocation.Hand);
            MainPhase main = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
            main.SummonableCards.Add(diviner);
            f.Duel.MainPhase = main;
            Require((int)ExecutorClass.GetMethod("EstimatedReflectionDamage", Flags).Invoke(f.Executor, null) == 8000,
                "Fixture did not reproduce the multi-hit forecast");
            Require((bool)ExecutorClass.GetMethod("ShouldCompleteSwordBridge", Flags).Invoke(f.Executor, null),
                "Missed Diviner/Ceremony/Ohime recovery");
            Require(!(bool)ExecutorClass.GetMethod("EnterBattlePhase", Flags).Invoke(f.Executor, null),
                "Entered Battle before the reachable one-hit finish");
        });
        Run("Resolved Uzuhime repeat attack takes precedence over Hu-Li", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 5;
            f.Duel.Phase = DuelPhase.BattleStart;
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(huli);
            ClientCard enemy = f.Add(85692042, CardLocation.MonsterZone, 1);
            Set(enemy, "Attack", 2000);
            f.Resolve(uzu);
            f.Executor.OnChainSolved(1);
            Require(ReferenceEquals(ExecutorClass.GetField("_repeatAttacker", Flags).GetValue(f.Executor), uzu),
                "Repeat attack source not recorded");
            BattlePhaseAction action = f.Executor.OnBattle(new[] { huli, uzu }, new[] { enemy });
            Require(action != null && action.Action == BattlePhaseAction.BattleAction.Attack &&
                ReferenceEquals(typeof(GameAI).GetField("_pendingAttacker", Flags).GetValue(f.AI), uzu),
                "Another attacker consumed the repeat opportunity");
        });
        Run("Main Phase 2: Ohime does not recover Sword solely to buff an enemy", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 5;
            f.Duel.Phase = DuelPhase.Main2;
            f.Add(Uzuhime, CardLocation.MonsterZone);
            f.Add(Diviner, CardLocation.MonsterZone);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Add(DoubleEdgedSword, CardLocation.Grave);
            ClientCard ohime = f.Add(Ohime, CardLocation.MonsterZone);
            Require(f.Score("ScoreActivation", ohime, Util.GetStringId(Ohime, 1)) == 0,
                "Sword recovered to empower an opponent after Battle");
        });
        Run("Blue-Eyes 13:32: established control holds Nadir and spare Normal Summon", () =>
        {
            Fixture f = new Fixture();
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            uzu.RawOverlays.Add(Sanaki);
            uzu.RawOverlays.Add(HaRe);
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(huli);
            ClientCard trap = f.Add(Spiritwalk, CardLocation.Hand);
            f.Add(DoubleEdgedSword, CardLocation.Hand);
            ClientCard nadir = f.Add(Nadir, CardLocation.Hand);
            ClientCard diviner = f.Add(Diviner, CardLocation.Hand);
            Require(f.Score("ScoreActivation", nadir, 0) == 0, "Nadir overextended a finished board");
            Require(f.Score("ScoreNormalSummon", diviner) == 0, "Unnecessary Diviner after control setup");
            Require(f.Score("ScoreSet", trap) > 0, "Stopped before setting the required interaction");
        });
        Run("Maximus held on secured board but allowed as a brick recovery engine", () =>
        {
            Fixture f = new Fixture();
            f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(Spiritwalk, CardLocation.Hand);
            ClientCard maximus = f.Add(Maximus, CardLocation.Hand);
            Require(f.Score("ScoreActivation", maximus, Util.GetStringId(Maximus, 0)) == 0,
                "Maximus exposed unnecessary body");
            Fixture recovery = new Fixture();
            recovery.Add(Garura, CardLocation.Grave);
            Require(recovery.Score("ScoreActivation", recovery.Add(Maximus, CardLocation.Hand),
                Util.GetStringId(Maximus, 0)) > 0, "Lost useful Dogmatika recovery");
        });
        Run("Maximus defaults to defense unless attack completes direct lethal", () =>
        {
            Fixture f = new Fixture();
            CardPosition[] choices = { CardPosition.FaceUpAttack, CardPosition.FaceUpDefence };
            Require(f.Executor.OnSelectPosition(Maximus, choices) == CardPosition.FaceUpDefence,
                "Maximus exposed its lower ATK on the first turn");
            f.Duel.Turn = 3;
            f.Duel.Fields[1].LifePoints = 1500;
            f.Duel.MainPhase = new MainPhase { CanBattlePhase = true };
            Require(f.Executor.OnSelectPosition(Maximus, choices) == CardPosition.FaceUpAttack,
                "Maximus lost a direct lethal attack");
        });
        Run("Blue-Eyes 13:32: prioritize Sword lethal over redundant Diviner", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 3;
            f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard enemy = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Set(enemy, "Attack", 2500);
            ClientCard sword = f.Add(DoubleEdgedSword, CardLocation.Hand);
            ClientCard diviner = f.Add(Diviner, CardLocation.Hand);
            MainPhase main = new MainPhase { CanBattlePhase = true };
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(sword);
            main.ActivableDescs.Add(0);
            main.SummonableCards.Add(diviner);
            Require(f.Score("ScoreNormalSummon", diviner, null, main) == 0,
                "Diviner consumed resources before Sword lethal");
            Require(f.Score("ScoreActivation", sword, 0, main) > 0, "Sword lethal rejected");
        });
        Run("Control stop condition is released after Hu-Li is removed", () =>
        {
            Fixture f = new Fixture();
            f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(Spiritwalk, CardLocation.Hand);
            ClientCard diviner = f.Add(Diviner, CardLocation.Hand);
            Require(f.Score("ScoreNormalSummon", diviner) == 0, "Failed to preserve follow-up");
            f.Move(huli, CardLocation.Grave);
            Require(f.Score("ScoreNormalSummon", diviner) > 0, "Board stop condition blocked recovery");
        });
        Run("Arena Witchcraft: unequipped Hu-Li opens Rondo after Nadir fails", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 2;
            ClientCard huli = f.Add(HuLi, CardLocation.Hand);
            f.Add(Nini, CardLocation.Hand);
            f.Add(Ring, CardLocation.Hand);
            ClientCard rondo = f.Add(79912449, CardLocation.Hand);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(f.Score("ScoreNormalSummon", huli) > 0, "Rejected legal Rondo anchor");
            Require(f.Score("ScoreActivation", rondo, 0) == 0, "Rondo activated before its anchor");
            f.Move(huli, CardLocation.MonsterZone);
            Require(f.Score("ScoreActivation", rondo, 0) > 0, "Incorrectly requires an equipped reflector");
        });
        Run("Arena Dark Magician: Ceremony can establish an anchor without Normal Summon", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 2;
            f.Add(HaRe, CardLocation.Hand);
            f.Add(Ring, CardLocation.Hand);
            f.Add(79912449, CardLocation.Hand);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            ClientCard ceremony = f.Add(GreatCeremony, CardLocation.Hand);
            Require(f.Score("ScoreActivation", ceremony, Util.GetStringId(GreatCeremony, 0)) > 0,
                "Missed Ceremony into Rondo recovery");
        });
        Run("Rivalry can give a bare Mikanko its first equip", () =>
        {
            Fixture f = new Fixture();
            ClientCard huli = f.Add(HuLi, CardLocation.Hand);
            f.Add(Rivalry, CardLocation.Hand);
            Require(f.Score("ScoreNormalSummon", huli) > 0, "Rivalry setup was treated as a brick");
            f.Move(huli, CardLocation.MonsterZone);
            Require((int)ExecutorClass.GetMethod("PreferredEquipIdFromDeck", Flags).Invoke(f.Executor, null)
                == WaterArabesque, "Failed to select first equip for bare Hu-Li");
        });
        Run("Arena Albaz: bank Sword when live Cartesia can consume the target", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 4;
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(FireDance, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(Spiritwalk, CardLocation.Hand);
            ClientCard sword = f.Add(DoubleEdgedSword, CardLocation.Hand);
            f.Add(95515789, CardLocation.MonsterZone, 1);
            f.Add(44146295, CardLocation.MonsterZone, 1);
            MainPhase main = new MainPhase { CanBattlePhase = true };
            Require(f.Score("ScoreActivation", sword, 0, main) == 0,
                "Sword wasted into public quick Fusion");
            ((HashSet<int>)ExecutorClass.GetField("_enemyFieldEffectsThisTurn", Flags).GetValue(f.Executor))
                .Add(95515789);
            Require(f.Score("ScoreActivation", sword, 0, main) > 0,
                "Sword still held after Cartesia spent its effect");
        });
        Run("Sword prefers a stable enemy over Spirit Dragon escape", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 2;
            f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard spirit = f.Add(59822133, CardLocation.MonsterZone, 1);
            Set(spirit, "Attack", 3500);
            ClientCard blue = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Duel.MainPhase = new MainPhase { CanBattlePhase = true };
            var targets = (IEnumerable<ClientCard>)ExecutorClass.GetMethod("EquipTargetOrder", Flags)
                .Invoke(f.Executor, new object[] { new[] { spirit, blue }, DoubleEdgedSword });
            Require(ReferenceEquals(targets.First(), blue), "Preferred a removable Sword target");
        });
        Run("Arena Yummy: choose protected four-summon control over exposed fifth summon", () =>
        {
            Fixture f = new Fixture();
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(huli);
            ClientCard hare = f.Add(HaRe, CardLocation.MonsterZone);
            f.Add(Sanaki, CardLocation.MonsterZone);
            ClientCard mayo = f.Add(57736667, CardLocation.Hand);
            ClientCard trap = f.Add(Spiritwalk, CardLocation.Hand);
            ClientCard uzu = f.Bot.ExtraDeck.First(c => c.Id == Uzuhime);
            ExecutorClass.GetField("_ownSummonsThisTurn", Flags).SetValue(f.Executor, 4);
            Require(f.Score("ScoreSpecialSummon", uzu) == 0, "Crossed Nibiru threshold needlessly");
            Require(f.Score("ScoreActivation", mayo, 0) > 0, "Lost the defensive equip");
            f.Move(mayo, CardLocation.SpellZone);
            mayo.SetEquipTarget(hare);
            Require(f.Score("ScoreSet", trap) > 0, "Failed to bank interaction");
            Require(f.Score("ScoreSpecialSummon", uzu) == 0, "Extended after defensive setup");
            f.Move(huli, CardLocation.Grave);
            Require(!(bool)ExecutorClass.GetMethod("NibiruSafeStop", Flags).Invoke(f.Executor, null),
                "Four-summon stop blocked recovery after disruption");
        });
        Run("Summon counter counts normal attempts and confirmed special summons then resets", () =>
        {
            Fixture f = new Fixture();
            ClientCard hare = f.Add(HaRe, CardLocation.MonsterZone);
            f.Duel.SummoningCards.Add(hare);
            f.Executor.OnSummoning();
            f.Duel.SummoningCards.Clear();
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Duel.LastSummonedCards.Add(huli);
            f.Executor.OnSpSummoned();
            Require((int)ExecutorClass.GetField("_ownSummonsThisTurn", Flags).GetValue(f.Executor) == 2,
                "Summon counter failed");
            f.Executor.OnNewTurn();
            Require((int)ExecutorClass.GetField("_ownSummonsThisTurn", Flags).GetValue(f.Executor) == 0,
                "Summon count leaked across turns");
        });
        Run("Arena Chain Burn: never take our own Sword-equipped enemy with Rondo", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 2;
            f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(huli);
            ClientCard enemy = f.Add(41999284, CardLocation.MonsterZone, 1);
            f.Add(DoubleEdgedSword, CardLocation.SpellZone).SetEquipTarget(enemy);
            ClientCard rondo = f.Add(79912449, CardLocation.Hand);
            f.Add(Spiritwalk, CardLocation.Hand);
            ExecutorClass.GetField("_attacksBlocked", Flags).SetValue(f.Executor, true);
            Require(f.Score("ScoreActivation", rondo, 0) == 0, "Rondo stole a Sword damage source");
        });
        Run("Rondo chooses a safe threat rather than our Sword target", () =>
        {
            Fixture f = new Fixture();
            f.Add(HuLi, CardLocation.MonsterZone);
            ClientCard swordTarget = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Add(DoubleEdgedSword, CardLocation.SpellZone).SetEquipTarget(swordTarget);
            ClientCard other = f.Add(Baronne, CardLocation.MonsterZone, 1);
            var targets = (IEnumerable<ClientCard>)ExecutorClass.GetMethod("EquipTargetOrder", Flags)
                .Invoke(f.Executor, new object[] { new[] { swordTarget, other }, 79912449 });
            Require(ReferenceEquals(targets.First(), other), "Rondo chose Sword target first");
        });
        Run("Arena Chain Burn: reserve set and resolution slots before Ring or Rondo", () =>
        {
            Fixture f = new Fixture();
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(FireDance, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(57736667, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            ClientCard spiritwalk = f.Add(Spiritwalk, CardLocation.Hand);
            ClientCard ring = f.Add(Ring, CardLocation.Hand);
            ClientCard rondo = f.Add(79912449, CardLocation.Hand);
            Require(f.Score("ScoreActivation", ring, 0) == 0, "Ring crowded out Spiritwalk");
            Require(f.Score("ScoreActivation", rondo, 0) == 0, "Rondo crowded out Spiritwalk");
            Require(f.Score("ScoreSet", spiritwalk) > 0, "Spiritwalk not set despite reserved slots");
        });
        Run("Arena Orcust: Ceremony summons Sanaki and mills second Sanaki", () =>
        {
            Fixture f = new Fixture();
            ClientCard sanaki = f.Add(Sanaki, CardLocation.Hand);
            f.Add(14558127, CardLocation.Hand);
            f.Add(Ring, CardLocation.Hand);
            f.Add(Promise, CardLocation.Hand);
            ClientCard ceremony = f.Add(GreatCeremony, CardLocation.Hand);
            Require(f.Score("ScoreActivation", ceremony, Util.GetStringId(GreatCeremony, 0)) > 0,
                "Rejected a reachable Ceremony starter");
            f.Resolve(ceremony);
            IsCard(f.Select(HintMsg.SpSummon, 1, 1, sanaki), Sanaki);
            f.Move(sanaki, CardLocation.MonsterZone);
            f.Move(ceremony, CardLocation.Grave);
            Require(f.Score("ScoreActivation", ceremony, Util.GetStringId(GreatCeremony, 1)) > 0,
                "Rejected independent Ceremony mill");
            f.Resolve(ceremony);
            IsCard(f.Select(HintMsg.ToGrave, 1, 1, Card(Sanaki, CardLocation.Deck),
                Card(57736667, CardLocation.Deck)), Sanaki);
            ClientCard milled = f.Add(Sanaki, CardLocation.Grave);
            f.Resolve(milled);
            IsCard(f.Select(HintMsg.Equip, 1, 1, sanaki), Sanaki);
            f.Move(milled, CardLocation.SpellZone);
            milled.SetEquipTarget(sanaki);
            f.Resolve(sanaki);
            IsCard(f.Select(HintMsg.SpSummon, 1, 1, Card(HaRe, CardLocation.Deck),
                Card(HuLi, CardLocation.Deck)), HaRe);
        });
        Run("Ceremony Sanaki bridge is not invented when second Sanaki is unavailable", () =>
        {
            Fixture f = new Fixture();
            f.Add(Sanaki, CardLocation.Hand);
            f.Add(Sanaki, CardLocation.Hand);
            ClientCard ceremony = f.Add(GreatCeremony, CardLocation.Hand);
            Require(f.Score("ScoreActivation", ceremony, Util.GetStringId(GreatCeremony, 0)) == 0,
                "Assumed a second Sanaki remained in Deck");
        });
        Run("Arena Maliss: Diviner plus Ohime chooses Noble instead of isolated Ceremony", () =>
        {
            Fixture f = new Fixture();
            f.Add(Diviner, CardLocation.MonsterZone);
            ClientCard ohime = f.Add(Ohime, CardLocation.Hand);
            f.Add(Ring, CardLocation.Hand);
            f.Add(Nini, CardLocation.Hand);
            f.Resolve(ohime);
            IsCard(f.Select(HintMsg.AddToHand, 1, 1, Card(GreatCeremony, CardLocation.Deck),
                Card(NobleTwins, CardLocation.Deck), Card(WaterArabesque, CardLocation.Deck)), NobleTwins);
        });
        Run("Arena BE2025: live Cosmic Blazar invalidates projected lethal", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 3;
            f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard blazar = f.Add(21123811, CardLocation.MonsterZone, 1);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Duel.Fields[1].LifePoints = 4000;
            ClientCard sword = f.Add(DoubleEdgedSword, CardLocation.Hand);
            ClientCard water = f.Add(WaterArabesque, CardLocation.Hand);
            MainPhase main = new MainPhase { CanBattlePhase = true };
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(water);
            main.ActivableDescs.Add(0);
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(sword);
            main.ActivableDescs.Add(0);
            Require(f.Score("ScoreActivation", sword, 0, main) == 0, "Sword wasted into battle skip");
            Require(f.Score("ScoreActivation", water, 0, main) > 0, "No live answer to Blazar considered");
            Require((int)ExecutorClass.GetMethod("EstimatedReflectionDamage", Flags).Invoke(f.Executor, null) == 0,
                "False lethal despite active battle skip");
            Require(!(bool)ExecutorClass.GetMethod("EnterBattlePhase", Flags).Invoke(f.Executor, null),
                "Entered battle instead of using available interaction");
            var targets = (IEnumerable<ClientCard>)ExecutorClass.GetMethod("EquipTargetOrder", Flags)
                .Invoke(f.Executor, new object[] { f.Duel.Fields[1].GetMonsters(), WaterArabesque });
            Require(ReferenceEquals(targets.First(), blazar), "Water did not prioritize battle stopper");
            f.Duel.Fields[1].MonsterZone[blazar.Sequence] = null;
            Require((int)ExecutorClass.GetMethod("EstimatedReflectionDamage", Flags).Invoke(f.Executor, null) > 0,
                "Forecast remained blocked after Blazar left");
        });
        Run("Cosmic Blazar is not a battle stopper under active TY-PHON", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 3;
            f.Add(21123811, CardLocation.MonsterZone, 1);
            f.Add(93039339, CardLocation.MonsterZone);
            Require(!(bool)ExecutorClass.GetMethod("HasLiveBattleStopper", Flags).Invoke(f.Executor, null),
                "Ignored TY-PHON's continuous activation restriction");
        });
        Run("Live Blazar with no main action permits bait but not a lethal forecast", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 3;
            f.Add(Uzuhime, CardLocation.MonsterZone);
            f.Add(21123811, CardLocation.MonsterZone, 1);
            f.Duel.MainPhase = new MainPhase { CanBattlePhase = true };
            Require((int)ExecutorClass.GetMethod("EstimatedReflectionDamage", Flags).Invoke(f.Executor, null) == 0,
                "Reported blocked damage as available");
            Require((bool)ExecutorClass.GetMethod("EnterBattlePhase", Flags).Invoke(f.Executor, null),
                "No fallback to force Blazar off field");
        });
        Run("Arena Yubel: Nightmare Pain invalidates lethal against non-Yubel monsters", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 3;
            f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard yubel = f.Add(78371393, CardLocation.MonsterZone, 1);
            ClientCard liebe = f.Add(26096328, CardLocation.MonsterZone, 1);
            ClientCard pain = f.Add(65261141, CardLocation.SpellZone, 1);
            ClientCard sword = f.Add(DoubleEdgedSword, CardLocation.Hand);
            MainPhase main = new MainPhase { CanBattlePhase = true, CanEndPhase = true };
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(sword);
            main.ActivableDescs.Add(0);
            Require((bool)ExecutorClass.GetMethod("NightmarePainActive", Flags).Invoke(f.Executor, null),
                "Missed public Nightmare Pain restriction");
            Require(!(bool)ExecutorClass.GetMethod("IsPublicBattleTarget", Flags).Invoke(f.Executor,
                new object[] { liebe }), "Forecast used an illegal non-Yubel target");
            Require((bool)ExecutorClass.GetMethod("IsPublicBattleTarget", Flags).Invoke(f.Executor,
                new object[] { yubel }), "Rejected legal Yubel target");
            Require(f.Score("ScoreActivation", sword, 0, main) == 0, "Wasted Sword against Nightmare Pain");
            Require((int)ExecutorClass.GetMethod("EstimatedReflectionDamage", Flags).Invoke(f.Executor, null) == 0,
                "Reported blocked battle damage as lethal");
            Require(!(bool)ExecutorClass.GetMethod("EnterBattlePhase", Flags).Invoke(f.Executor, null),
                "Entered mandatory-attack battle unnecessarily");
            f.Duel.Fields[1].SpellZone[pain.Sequence] = null;
            Require((bool)ExecutorClass.GetMethod("IsPublicBattleTarget", Flags).Invoke(f.Executor,
                new object[] { liebe }), "Attack restriction persisted after Nightmare Pain left");
            Require((int)ExecutorClass.GetMethod("EstimatedReflectionDamage", Flags).Invoke(f.Executor, null) > 0,
                "Failed to restore reflection forecast after removal");
        });
        Run("Arena Yubel: Ring frees a full backrow only with a live follow-up", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 3;
            ClientCard huli = f.Add(HuLi, CardLocation.MonsterZone);
            f.Add(WaterArabesque, CardLocation.SpellZone).SetEquipTarget(huli);
            ClientCard ring = f.Add(Ring, CardLocation.SpellZone);
            ring.SetEquipTarget(huli);
            f.Add(57736667, CardLocation.SpellZone).SetEquipTarget(huli);
            f.Add(79912449, CardLocation.SpellZone);
            f.Add(41927278, CardLocation.SpellZone);
            f.Add(78371393, CardLocation.MonsterZone, 1);
            f.Add(65261141, CardLocation.SpellZone, 1);
            Require(f.Score("ScoreActivation", ring, Util.GetStringId(Ring, 1)) == 0,
                "Sacrificed Ring without a follow-up");
            f.Add(NobleTwins, CardLocation.Hand);
            Require(f.Score("ScoreActivation", ring, Util.GetStringId(Ring, 1)) == 0,
                "Noble requires two free zones; one freed slot is not enough");
            ClientCard nadir = f.Add(Nadir, CardLocation.Hand);
            Require(f.Score("ScoreActivation", ring, Util.GetStringId(Ring, 1)) > 0,
                "Failed to free backrow for Nadir/Ntss removal");
            f.Move(ring, CardLocation.Grave);
            Require(f.Score("ScoreActivation", nadir, 0) > 0,
                "Failed to take legal removal route after freeing the zone");
            ClientCard pain = f.Duel.Fields[1].GetSpells().First(c => c.Id == 65261141);
            ClientCard yubel = f.Duel.Fields[1].GetMonsters().First(c => c.Id == 78371393);
            ClientCard ntss = f.Add(Ntss, CardLocation.Grave);
            f.Resolve(ntss);
            IsCard(f.Select(HintMsg.Destroy, 1, 1, yubel, pain), 65261141);
        });
        Run("Actual legal attack offer replans instead of canceling a profitable attack", () =>
        {
            Fixture f = new Fixture();
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard oldTarget = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            ClientCard legal = f.Add(90809975, CardLocation.MonsterZone, 1);
            f.AI.Attack(uzu, oldTarget);
            var result = f.AI.OnSelectCard(new[] { legal }, 1, 1, HintMsg.AttackTarget, true);
            Require(result.Count == 1 && ReferenceEquals(result[0], legal),
                "Canceled rather than selecting profitable offered target");
        });
        Run("Actual legal attack offer cancels unprofitable reflection without retrying", () =>
        {
            Fixture f = new Fixture();
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard oldTarget = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            ClientCard legal = f.Add(78371393, CardLocation.MonsterZone, 1);
            f.AI.Attack(uzu, oldTarget);
            var result = f.AI.OnSelectCard(new[] { legal }, 1, 1, HintMsg.AttackTarget, true);
            Require(result.Count == 0, "Forced unprofitable attack");
            var blocked = (ISet<ClientCard>)typeof(GameAI).GetField(
                "_attackersWithInvalidPreselectedTarget", Flags).GetValue(f.AI);
            Require(blocked.Contains(uzu), "Canceled attacker not excluded from immediate retry");
        });
        Run("Noncancelable attack selects least harmful legal target", () =>
        {
            Fixture f = new Fixture();
            ClientCard attacker = f.Add(Diviner, CardLocation.MonsterZone);
            ClientCard high = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            ClientCard low = f.Add(90809975, CardLocation.MonsterZone, 1);
            f.Duel.Fields[0].LifePoints = 100;
            f.AI.Attack(attacker, high);
            var result = f.AI.OnSelectCard(new[] { high, low }, 1, 1, HintMsg.AttackTarget, false);
            Require(result.Count == 1 && ReferenceEquals(result[0], low),
                "Mandatory attack chose more damaging target");
        });
        Run("Dupe Frog prevents false lethal against Toadally Awesome", () =>
        {
            Fixture f = new Fixture();
            ClientCard uzu = f.Add(Uzuhime, CardLocation.MonsterZone);
            ClientCard toad = f.Add(90809975, CardLocation.MonsterZone, 1);
            ClientCard frog = f.Add(46239604, CardLocation.MonsterZone, 1);
            Set(frog, "Attack", 100);
            f.Add(DoubleEdgedSword, CardLocation.SpellZone).SetEquipTarget(toad);
            f.Duel.Turn = 2;
            f.Duel.MainPhase = new MainPhase { CanBattlePhase = true };
            Require(!(bool)ExecutorClass.GetMethod("IsPublicBattleTarget", Flags)
                .Invoke(f.Executor, new object[] { toad }), "Dupe Frog restriction ignored");
            Require((int)ExecutorClass.GetMethod("EstimatedReflectionDamage", Flags)
                .Invoke(f.Executor, null) == 100, "Forecast included protected Toadally Awesome");
            f.Duel.Fields[1].MonsterZone[frog.Sequence] = null;
            Require((bool)ExecutorClass.GetMethod("IsPublicBattleTarget", Flags)
                .Invoke(f.Executor, new object[] { toad }), "Restriction persisted after Dupe Frog left");
        });
        Run("Extra Deck contains all three Uzuhime copies", () =>
        {
            Require(ExtraDeck.Count(id => id == Uzuhime) == 3, "Uzuhime count drifted from the supplied deck");
        });
    }

    private static Fixture PostStorm()
    {
        var f = new Fixture();
        f.Duel.Turn = 2;
        f.Duel.Fields[1].LifePoints = 4000;
        f.Add(Ohime, CardLocation.Hand);
        f.Add(NobleTwins, CardLocation.Hand);
        f.Add(HiddenArmory, CardLocation.Hand);
        f.Add(Rondo, CardLocation.Hand);
        f.Add(14532163, CardLocation.Grave);
        f.Add(PhoenixEnforcer, CardLocation.MonsterZone, 1);
        return f;
    }

    private static void Continuations()
    {
        Run("Live Harpie replay uses Nadir before exposing Diviner or Water", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 2;
            f.Add(Diviner, CardLocation.MonsterZone);
            f.Add(Diviner, CardLocation.Hand);
            ClientCard ohime = f.Add(Ohime, CardLocation.Hand);
            f.Add(GreatCeremony, CardLocation.Hand);
            f.Add(FireDance, CardLocation.Hand);
            ClientCard nadir = f.Add(Nadir, CardLocation.Hand);
            ClientCard slash = f.Add(63261835, CardLocation.MonsterZone, 1);
            ClientCard other = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(f.ChooseActivation(ohime, nadir) == nadir, "Did not clear a live response before the engine");
            f.Resolve(nadir);
            ClientCard ntss = Card(Ntss, CardLocation.Extra);
            Require(f.Select(HintMsg.ToGrave, 1, 1, Card(Garura, CardLocation.Extra), ntss)[0] == ntss,
                "Nadir failed to send N'tss");
            f.Resolve(f.Add(Ntss, CardLocation.Grave));
            Require(f.Select(HintMsg.Destroy, 1, 1, other, slash)[0] == slash,
                "N'tss missed the reply that breaks our line");
        });
        Run("Live Harpie replay preserves Ceremony's Ohime and picks a safe Water host", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 2;
            ClientCard diviner = f.Add(Diviner, CardLocation.MonsterZone);
            ClientCard spare = f.Add(Diviner, CardLocation.Hand);
            ClientCard ohime = f.Add(Ohime, CardLocation.Hand);
            f.Add(GreatCeremony, CardLocation.Hand);
            f.Add(FireDance, CardLocation.Hand);
            ClientCard slash = f.Add(63261835, CardLocation.MonsterZone, 1);
            f.Resolve(ohime);
            IsCard(f.Select(HintMsg.Discard, 1, 1, spare, ohime), Diviner);
            f.Duel.CurrentChain.Clear();
            f.Duel.CurrentChainInfo.Clear();
            f.Duel.SolvingChainIndex = 0;
            ClientCard water = f.Add(WaterArabesque, CardLocation.Hand);
            Require(f.ChooseActivation(water) == null, "Water offered up its only vulnerable host");
            ClientCard safe = f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            Require(f.ChooseActivation(water) == water, "Water refused a safe enemy host");
            f.Resolve(water);
            Require(f.Select(HintMsg.Equip, 1, 1, diviner, slash, safe)[0] == safe, "Water exposed Diviner");
        });
        Run("Observed Cyber Slash use releases the Water hold", () =>
        {
            Fixture f = new Fixture();
            f.Duel.Turn = 2;
            ClientCard slash = f.Add(63261835, CardLocation.MonsterZone, 1);
            ClientCard water = f.Add(WaterArabesque, CardLocation.Hand);
            Require(f.ChooseActivation(water) == null, "Treated live Slash as a safe target");
            f.Resolve(slash, -1);
            f.Executor.OnChaining(1, slash);
            f.Executor.OnChainEnd();
            f.Duel.CurrentChain.Clear();
            f.Duel.CurrentChainInfo.Clear();
            f.Duel.SolvingChainIndex = 0;
            Require(f.ChooseActivation(water) == water, "Failed to replan after Cyber Slash spent its effect");
        });
        Run("A post-Storm offers select a development engine", () =>
        {
            Fixture f = PostStorm();
            ClientCard chosen = f.ChooseActivation(f.Bot.Hand.ToArray());
            Require(chosen != null && (chosen.Id == Ohime || chosen.Id == NobleTwins), "No engine chosen");
        });
        Run("B Ohime searches a continuation and preserves the only unused Noble", () =>
        {
            Fixture f = PostStorm();
            f.Resolve(f.Bot.Hand.Single(c => c.Id == Ohime));
            IsCard(f.Select(HintMsg.AddToHand, 1, 1,
                Card(WaterArabesque, CardLocation.Deck), Card(GreatCeremony, CardLocation.Deck)), GreatCeremony);
            f.Add(GreatCeremony, CardLocation.Hand);
            IList<ClientCard> discard = f.Select(HintMsg.Discard, 1, 1, f.Bot.Hand.ToArray());
            Require(discard[0].Id != NobleTwins && discard[0].Id != Ohime, "Discard destroyed a viable route");
            Console.WriteLine("TRACE discard " + discard[0].Name);
        });
        Run("C Noble Sets an independently usable Fire Dance when Ceremony is unavailable", () =>
        {
            Fixture f = new Fixture();
            ClientCard noble = f.Add(NobleTwins, CardLocation.SpellZone);
            f.Resolve(noble, Util.GetStringId(NobleTwins, 0));
            IsCard(f.Select(HintMsg.ToGrave, 1, 1, Card(HuLi, CardLocation.Deck), Card(HaRe, CardLocation.Deck)), HaRe);
            f.Add(HaRe, CardLocation.Grave);
            IsCard(f.Select(HintMsg.Set, 1, 1, Card(GreatCeremony, CardLocation.Deck), Card(FireDance, CardLocation.Deck)), FireDance);
        });
        Run("D live DPE deters Water with no fallback, spent DPE permits the same offer", () =>
        {
            Fixture f = new Fixture();
            ClientCard dpe = f.Add(PhoenixEnforcer, CardLocation.MonsterZone, 1);
            ClientCard water = f.Add(WaterArabesque, CardLocation.Hand);
            Require(f.ChooseActivation(water) == null, "Exposed sole Water to DPE");
            f.Resolve(dpe, Util.GetStringId(PhoenixEnforcer, 0));
            f.Executor.OnChaining(1, dpe);
            f.Executor.OnChainEnd();
            f.Duel.CurrentChain.Clear();
            f.Duel.CurrentChainInfo.Clear();
            f.Duel.SolvingChainIndex = 0;
            Require(f.ChooseActivation(water) == water, "Did not replan after observed DPE use");
        });
        Run("E no Armory without equip continuation or when it costs the only Normal Summon", () =>
        {
            Fixture f = new Fixture();
            ClientCard armory = f.Add(HiddenArmory, CardLocation.Hand);
            Require(f.ChooseActivation(armory) == null, "Armory searched with no host");
            while (f.Bot.HasInDeck(FireDance))
                f.Add(FireDance, CardLocation.Removed);
            f.Add(HuLi, CardLocation.Hand);
            Require(f.ChooseActivation(armory) == null, "Armory counted the Normal Summon it prevents");
            f.Add(HuLi, CardLocation.MonsterZone);
            Require(f.ChooseActivation(armory) == armory, "Armory missed the existing host");
        });
        Run("F with Water spent, Ceremony establishes Ohime before ending", () =>
        {
            Fixture f = PostStorm();
            f.Add(WaterArabesque, CardLocation.Grave);
            ClientCard ceremony = f.Add(GreatCeremony, CardLocation.Hand);
            ClientCard chosen = f.ChooseActivation(ceremony);
            Require(chosen == ceremony, "Passed with a legal reflector continuation");
            f.Resolve(ceremony);
            IsCard(f.Select(HintMsg.SpSummon, 1, 1, f.Bot.Hand.Single(c => c.Id == Ohime)), Ohime);
        });
        Run("G discard Noble when its overlay branch delivers an otherwise missing reflector", () =>
        {
            Fixture f = new Fixture();
            ClientCard ohime = f.Add(Ohime, CardLocation.Hand);
            ClientCard noble = f.Add(NobleTwins, CardLocation.Hand);
            ClientCard xyz = f.Add(62709239, CardLocation.MonsterZone);
            xyz.RawOverlays.Add(Sanaki);
            while (f.Bot.HasInDeck(FireDance))
                f.Add(FireDance, CardLocation.Removed);
            while (f.Bot.HasInDeck(WaterArabesque))
                f.Add(WaterArabesque, CardLocation.Removed);
            while (f.Bot.HasInDeck(57736667))
                f.Add(57736667, CardLocation.Removed);
            f.Resolve(ohime);
            IsCard(f.Select(HintMsg.Discard, 1, 1, ohime, noble), NobleTwins);
        });
        Run("G Water remains a valid Ohime search against an ordinary face-up body", () =>
        {
            Fixture f = new Fixture();
            ClientCard ohime = f.Add(Ohime, CardLocation.Hand);
            f.Add(Rondo, CardLocation.Hand);
            f.Add(BlueEyes, CardLocation.MonsterZone, 1);
            f.Resolve(ohime);
            IsCard(f.Select(HintMsg.AddToHand, 1, 1, Card(FireDance, CardLocation.Deck),
                Card(WaterArabesque, CardLocation.Deck)), WaterArabesque);
        });
        Run("G pass when the only legal search burns resources without developing", () =>
        {
            Fixture f = PostStorm();
            foreach (ClientCard card in f.Bot.Hand.ToArray())
                if (card.Id != HiddenArmory) f.Move(card, CardLocation.Grave);
            Require(f.ChooseActivation(f.Bot.Hand.Single()) == null, "Forced a dead Armory activation");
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
        typeof(Executor).Assembly.GetType("WindBot.Program").GetProperty("Rand", Flags)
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
        Continuations();
        Dictionary<string, object> report = new Dictionary<string, object>
        {
            { "format", "mikanko-focused-checks-v16" },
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
