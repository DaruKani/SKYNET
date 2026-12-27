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
using C = WindBot.Game.AI.Decks.ToonExecutor.CardId;
using BP = WindBot.Game.AI.Decks.ToonBurnPlanner;

// Reconstructed observed-state fixtures from Toon-20261129-173226.log.
// These exercise the real executor's decisions, not Lua or a native duel.
internal static class ToonFtkChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    // Opposing examples are fixture data only.
    private const int Rakshasa = 57283005, Georgius = 70522875, Baronne = 84815190;
    private const int TriangleEcstasy = 27533198, InstantKillDance = 44618916;
    private const int Swordmaster = 90139089, DragonNecromancer = 22011594;
    private static List<NamedCard> Initial;
    private static int Failures;
    private static int Checks;

    private sealed class Fixture
    {
        public readonly Duel Duel = new Duel();
        public readonly GameAI AI;
        public readonly ToonExecutor Bot;
        public Fixture()
        {
            for (int i = 0; i < 2; i++)
            {
                Duel.Fields[i].Init(0, i == 0 ? 15 : 0, i);
                Duel.Fields[i].LifePoints = 8000;
            }
            Duel.Fields[0].SetInitialDeck(Initial);
            Duel.Turn = 1;
            Duel.Player = 0;
            Duel.Phase = DuelPhase.Main1;
            AI = new GameAI(new GameClient(new WindBotInfo { Name = "ToonQA", Dialog = "default", Chat = false }), Duel);
            Bot = new ToonExecutor(AI, Duel);
            AI.Executor = Bot;
        }

        public ClientCard Card(int id, CardLocation location, int zone = 0, bool add = true)
        {
            var c = new ClientCard(id, location, zone, (int)CardPosition.FaceUpAttack);
            c.Controller = 0;
            if (c.Data == null) throw new InvalidOperationException("Missing card " + id);
            foreach (string p in new[] { "Type", "Attack", "Defense", "Attribute", "Race", "Level" })
                typeof(ClientCard).GetProperty(p).SetValue(c, c.Data.GetType().GetProperty(p).GetValue(c.Data, null), null);
            if (!add) return c;
            var field = Duel.Fields[0];
            if (location == CardLocation.MonsterZone) field.MonsterZone[zone] = c;
            else if (location == CardLocation.SpellZone) field.SpellZone[zone] = c;
            else if (location == CardLocation.Hand) field.Hand.Add(c);
            else if (location == CardLocation.Grave) field.Graveyard.Add(c);
            else if (location == CardLocation.Removed) field.Banished.Add(c);
            if (Initial.Any(x => x.Id == id))
                typeof(ClientField).GetMethod("TrackRemoveFromDeck", Flags).Invoke(field, new object[] { id });
            return c;
        }

        public void Offer(ClientCard card, int desc)
        {
            var main = Duel.MainPhase;
            main.CanEndPhase = true;
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(card);
            main.ActivableDescs.Add(desc);
        }

        public void Route()
        {
            Set("_routeChosen", true);
            Set("_ftk", true);
        }
        public void Set(string n, object v) { typeof(ToonExecutor).GetField(n, Flags).SetValue(Bot, v); }
        public object Call(string n, params object[] args)
        {
            return typeof(ToonExecutor).GetMethod(n, Flags).Invoke(Bot, args);
        }
        public bool Handler(string name, ClientCard c, int desc, ExecutorType type = ExecutorType.Activate)
        {
            Bot.SetCard(type, c, desc);
            return (bool)Call(name);
        }
        public void Chain(ClientCard c, int desc)
        {
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.CurrentChain.Add(c);
            Duel.CurrentChainInfo.Add(new ChainInfo(c, 0, desc));
            Duel.LastChainPlayer = 0;
            Duel.SolvingChainIndex = 1;
        }
        public void ClearChain()
        {
            Duel.CurrentChain.Clear();
            Duel.CurrentChainInfo.Clear();
            Duel.SolvingChainIndex = 0;
            Bot.OnChainEnd();
        }
        public int Search(int source, params int[] ids)
        {
            return ids.OrderByDescending(id => (int)Call("SearchScore", Card(id, CardLocation.Deck, 0, false), source)).First();
        }
    }
    private static void Check(string name, Func<bool> run)
    {
        Checks++;
        try
        {
            if (run()) { Console.WriteLine("PASS " + name); return; }
            Console.WriteLine("FAIL " + name);
        }
        catch (Exception e) { Console.WriteLine("ERROR " + name + ": " + e.GetBaseException().Message); }
        Failures++;
    }
    private static BP.State BurnFixture(int lp)
    {
        return new BP.State { Life = lp, OtherBodies = 1, SearchAllowed = true,
            GraveAllowed = true, WorldUp = true, WorldSearches = 2 };
    }

    private static Fixture LostWorld()
    {
        var f = new Fixture(); f.Route(); f.Set("_pureLine", true);
        f.Set("_normalUsed", true); f.Set("_worldSearches", 1);
        f.Card(C.Table, CardLocation.Grave); f.Card(C.World, CardLocation.Grave);
        f.Card(C.Box, CardLocation.Hand); f.Card(C.Blue, CardLocation.Hand);
        f.Card(C.Ash, CardLocation.Hand);
        f.Offer(f.Card(C.Cat, CardLocation.MonsterZone), C.Cat * 16 + 1);
        return f;
    }

    private static void RabbitRecoveryChecks()
    {
        Check("100548: lost World leaves a Cat tribute into Rabbit instead of End", () =>
        {
            var f = LostWorld();
            var cat = f.Duel.MainPhase.ActivableCards.Single();
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.Activate) return false;
            f.Chain(cat, C.Cat * 16 + 1);
            var cost = new List<ClientCard> { cat };
            var rabbit = f.Card(C.Rabbit, CardLocation.Deck, 0, false);
            var targets = new List<ClientCard> { f.Card(C.Magician, CardLocation.Deck, 0, false), rabbit };
            return f.Bot.OnSelectCard(cost, 1, 1, HintMsg.Release, false).Single() == cat &&
                f.Bot.OnSelectCard(targets, 1, 1, HintMsg.SpSummon, false).Single() == rabbit &&
                !(bool)f.Call("Ftk");
        });
        Check("World recovery preserves Cat when an offered tutor can restart burn", () =>
        {
            var f = LostWorld();
            f.Offer(f.Card(C.Bookmark, CardLocation.Hand), 0);
            var action = f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
            return action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1 &&
                f.Search(C.Bookmark, C.Blue, C.Rabbit, C.World, C.Box) == C.World;
        });
        Check("Spent Rabbit can be replaced while retaining Cat for the next turn", () =>
        {
            var f = LostWorld();
            var cat = f.Duel.MainPhase.ActivableCards.Single();
            var spent = f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.Activate) return false;
            f.Chain(cat, C.Cat * 16 + 1);
            return f.Bot.OnSelectCard(new List<ClientCard> { cat, spent }, 1, 1, HintMsg.Release, false)
                .Single() == spent;
        });
        Check("Rabbit restores a missing field for Box even after the last search", () =>
        {
            var f = LostWorld(); f.Set("_worldSearches", 3); f.Set("_rabbitPlacements", 2);
            f.Offer(f.Card(C.Rabbit, CardLocation.MonsterZone, 1), C.Rabbit * 16 + 2);
            var action = f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
            return action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1;
        });
        Check("Use the held World when Rabbit is in hand without a summon offer", () =>
        {
            var f = LostWorld();
            f.Card(C.Rabbit, CardLocation.Hand);
            f.Offer(f.Card(C.World, CardLocation.Hand), 0);
            var action = f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
            return action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1;
        });
        Check("Extra Rabbit summon takes priority over spending Cat and Bookmark", () =>
        {
            var f = LostWorld();
            f.Offer(f.Card(C.Bookmark, CardLocation.Hand), 0);
            f.Duel.MainPhase.SummonableCards.Add(f.Card(C.Rabbit, CardLocation.Hand));
            return f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action == MainPhaseAction.MainAction.Summon;
        });
        Check("A stranded tutor cannot block a legal Cat summon with no Rabbit", () =>
        {
            var f = new Fixture(); f.Card(C.Table, CardLocation.Hand);
            f.Duel.MainPhase.CanEndPhase = true;
            f.Duel.MainPhase.SummonableCards.Add(f.Card(C.Cat, CardLocation.Hand));
            return f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action == MainPhaseAction.MainAction.Summon;
        });
        Check("A stranded tutor and unplayable Rabbit do not block Cat recovery", () =>
        {
            var f = LostWorld();
            f.Card(C.Bookmark, CardLocation.Hand); f.Card(C.Rabbit, CardLocation.Hand);
            return f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action == MainPhaseAction.MainAction.Activate;
        });
        Check("Cat recovery requires a fresh Cat, a summon target and World in deck", () =>
        {
            foreach (int missing in new[] { C.Cat, C.World, C.Rabbit })
            {
                var f = LostWorld(); f.Set("_ftk", false);
                if (missing == C.Cat) f.Set("_catUsed", true);
                else for (int i = 0; i < (missing == C.World ? 2 : 3); i++)
                    f.Card(missing, CardLocation.Removed);
                if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action == MainPhaseAction.MainAction.Activate) return false;
            }
            return true;
        });
        Check("095300: Ash on Rabbit leaves Bookmark activation and extra Cat summon", () =>
        {
            var f = new Fixture(); f.Route(); f.Set("_normalUsed", true);
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone, 2);
            var book = f.Card(C.Bookmark, CardLocation.Hand);
            var cat = f.Card(C.Cat, CardLocation.Hand);
            f.Card(C.Ash, CardLocation.Hand);
            var terror = f.Card(C.Terror, CardLocation.Hand);
            if (!f.Handler("RabbitEffect", rabbit, C.Rabbit * 16 + 2)) return false;
            f.Chain(rabbit, C.Rabbit * 16 + 2);
            f.Duel.NegatedChainIndexList.Add(1);
            f.Bot.OnChainSolved(1); f.ClearChain(); f.Duel.NegatedChainIndexList.Clear();

            var main = f.Duel.MainPhase;
            main.CanEndPhase = true;
            main.SummonableCards.Add(cat);
            main.SpellSetableCards.Add(book); main.SpellSetableCards.Add(terror);
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(book); main.ActivableDescs.Add(0);
            if (f.AI.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.Activate) return false;
            f.Chain(book, 0);
            var world = f.Card(C.World, CardLocation.Deck, 0, false);
            var offered = new List<ClientCard> { f.Card(C.Eyes, CardLocation.Deck, 0, false), world,
                f.Card(C.Blue, CardLocation.Deck, 0, false), f.Card(C.Box, CardLocation.Deck, 0, false) };
            var choice = f.Bot.OnSelectCard(offered, 1, 1, HintMsg.AddToHand, false);
            if (choice == null || choice.Single() != world) return false;
            f.ClearChain();
            f.Duel.Fields[0].Hand.Remove(book); f.Duel.Fields[0].Graveyard.Add(book);
            f.Card(C.World, CardLocation.SpellZone, 5);
            return f.Handler("SummonCat", cat, -1, ExecutorType.Summon) && (bool)f.Call("Ftk");
        });
        Check("Free Rabbit placement wins over spending Bookmark, including after a reset", () =>
        {
            var f = new Fixture(); f.Set("_interrupted", true);
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
            var book = f.Card(C.Bookmark, CardLocation.Hand);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(rabbit);
            f.Duel.MainPhase.ActivableDescs.Add(C.Rabbit * 16 + 2);
            return !f.Handler("OpeningWorldTutor", book, 0) &&
                f.Handler("RabbitEffect", rabbit, C.Rabbit * 16 + 2);
        });
        Check("Rabbit counts only a confirmed placement, then resets on the next turn", () =>
        {
            var f = new Fixture(); f.Route();
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
            var world = f.Card(C.World, CardLocation.Deck, 0, false);
            var count = typeof(ToonExecutor).GetField("_rabbitPlacements", Flags);
            if (!f.Handler("RabbitEffect", rabbit, C.Rabbit * 16 + 2) ||
                (int)count.GetValue(f.Bot) != 0) return false;
            f.Chain(rabbit, C.Rabbit * 16 + 2);
            f.Bot.OnMove(world, 0, (int)CardLocation.Deck, 0, (int)CardLocation.SpellZone);
            f.ClearChain();
            if ((int)count.GetValue(f.Bot) != 1) return false;
            f.Bot.OnNewTurn();
            return (int)count.GetValue(f.Bot) == 0;
        });
        Check("Spent Rabbit cannot strand Cat behind an unoffered tutor", () =>
        {
            var f = new Fixture(); f.Set("_normalUsed", true);
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Bookmark, CardLocation.Hand);
            var cat = f.Card(C.Cat, CardLocation.Hand);
            f.Duel.MainPhase.SummonableCards.Add(cat);
            f.Duel.MainPhase.CanEndPhase = true;
            return f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action == MainPhaseAction.MainAction.Summon;
        });
        Check("Spent Rabbit uses Table for World even with another Rabbit in hand", () =>
        {
            var f = new Fixture(); f.Set("_normalUsed", true);
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Rabbit, CardLocation.Hand);
            var table = f.Card(C.Table, CardLocation.Hand);
            return f.Handler("OpeningWorldTutor", table, 0) &&
                f.Search(C.Table, C.Table, C.Blue, C.Bookmark, C.World) == C.World &&
                f.Handler("WorldEffect", f.Card(C.World, CardLocation.Hand), 0);
        });
    }

    private static Fixture FreshBlue(out ClientCard blue)
    {
        var f = new Fixture(); f.Duel.Turn = 3;
        f.Duel.MainPhase.CanBattlePhase = f.Duel.MainPhase.CanEndPhase = true;
        f.Set("_catUsed", true); f.Set("_normalUsed", true);
        f.Card(C.Magician, CardLocation.Removed);
        f.Card(C.World, CardLocation.SpellZone, 5);
        f.Card(C.Rabbit, CardLocation.MonsterZone);
        f.Card(C.Cat, CardLocation.MonsterZone, 1);
        blue = f.Card(C.Blue, CardLocation.MonsterZone, 2);
        f.Bot.OnMove(blue, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
        var blocker = f.Card(17101624, CardLocation.MonsterZone, 0, false);
        blocker.Position = (int)CardPosition.FaceUpDefence;
        blocker.Controller = 1; f.Duel.Fields[1].MonsterZone[0] = blocker;
        return f;
    }

    private static ClientCard OpposingCard(Fixture f, int code, CardLocation location, int zone = 0)
    {
        var card = f.Card(code, location, zone, false);
        card.Controller = 1;
        if (location == CardLocation.MonsterZone) f.Duel.Fields[1].MonsterZone[zone] = card;
        if (location == CardLocation.SpellZone) f.Duel.Fields[1].SpellZone[zone] = card;
        if (location == CardLocation.Hand) f.Duel.Fields[1].Hand.Add(card);
        return card;
    }

    private static Fixture MindDeclaration(out ClientCard mind, out ClientCard terror)
    {
        var f = new Fixture(); f.Duel.Player = 1; f.Duel.Turn = 2;
        mind = f.Card(C.Mind, CardLocation.SpellZone);
        terror = f.Card(C.Terror, CardLocation.SpellZone, 1);
        terror.Position = (int)CardPosition.FaceDownDefence;
        f.Card(C.World, CardLocation.SpellZone, 5);
        f.Card(C.Box, CardLocation.MonsterZone);
        OpposingCard(f, C.Cat, CardLocation.MonsterZone);
        if (!f.Handler("MindEffect", mind, C.Mind * 16 + 1) ||
            f.Bot.OnAnnounceCard(new[] { C.Blue, C.Cat }) != C.Cat)
            throw new InvalidOperationException("Missing Mind Scan declaration");
        f.Bot.OnChaining(0, mind);
        f.Chain(mind, C.Mind * 16 + 1);
        return f;
    }

    private static void ResolveMind(Fixture f, bool negated = false)
    {
        if (negated) f.Duel.NegatedChainIndexList.Add(1);
        f.Bot.OnChainSolved(1);
        f.ClearChain();
        f.Duel.NegatedChainIndexList.Clear();
    }

    private static int RespondTo(Fixture f, ClientCard enemy, params ClientCard[] responses)
    {
        f.Duel.SolvingChainIndex = 0;
        f.Duel.LastChainPlayer = 1;
        f.Duel.CurrentChain.Add(enemy);
        f.Duel.CurrentChainInfo.Add(new ChainInfo(enemy, 1, 0));
        return f.AI.OnSelectChain(responses, new int[responses.Length], new bool[responses.Length]);
    }

    private static void MindCoverageChecks()
    {
        Check("Terror holds against a resolved name but answers a different top link", () =>
        {
            ClientCard mind, terror;
            var f = MindDeclaration(out mind, out terror);
            ResolveMind(f);
            f.Duel.Phase = DuelPhase.Main2; f.Bot.OnNewPhase();
            if (RespondTo(f, f.Duel.Fields[1].MonsterZone[0], terror) != -1) return false;
            return RespondTo(f, OpposingCard(f, C.Rabbit, CardLocation.MonsterZone, 1), terror) == 0;
        });
        Check("Mind coverage saves Terror, Ash and Imperm against a second copy of the declared name", () =>
        {
            ClientCard mind, terror;
            var f = MindDeclaration(out mind, out terror);
            ResolveMind(f);
            var ash = f.Card(C.Ash, CardLocation.Hand);
            var imperm = f.Card(C.Imperm, CardLocation.SpellZone, 2);
            imperm.Position = (int)CardPosition.FaceDownDefence;
            return RespondTo(f, OpposingCard(f, C.Cat, CardLocation.MonsterZone, 1), terror, ash, imperm) == -1;
        });
        Check("Terror can answer a name chained above an unresolved declaration", () =>
        {
            ClientCard mind, terror;
            var f = MindDeclaration(out mind, out terror);
            return RespondTo(f, f.Duel.Fields[1].MonsterZone[0], terror) == 0;
        });
        Check("Terror remains available after Mind Scan is negated or leaves before resolution", () =>
        {
            foreach (bool negated in new[] { true, false })
            {
                ClientCard mind, terror;
                var f = MindDeclaration(out mind, out terror);
                if (!negated) f.Bot.OnMove(mind, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
                ResolveMind(f, negated);
                if (RespondTo(f, f.Duel.Fields[1].MonsterZone[0], terror) != 0) return false;
            }
            return true;
        });
        Check("Terror resumes when Mind Scan leaves, is replaced, is disabled or flips down and back", () =>
        {
            for (int mode = 0; mode < 4; mode++)
            {
                ClientCard mind, terror;
                var f = MindDeclaration(out mind, out terror);
                ResolveMind(f);
                if (mode == 0)
                {
                    f.Bot.OnMove(mind, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Removed);
                    f.Bot.OnMove(mind, 0, (int)CardLocation.Removed, 0, (int)CardLocation.SpellZone);
                }
                if (mode == 1) f.Duel.Fields[0].SpellZone[0] = f.Card(C.Mind, CardLocation.SpellZone, 0, false);
                if (mode == 2) typeof(ClientCard).GetProperty("Disabled").SetValue(mind, 1, null);
                if (mode == 3)
                {
                    f.Bot.OnPosChange(mind, (int)CardPosition.FaceUp, (int)CardPosition.FaceDown);
                    f.Bot.OnPosChange(mind, (int)CardPosition.FaceDown, (int)CardPosition.FaceUp);
                }
                if (RespondTo(f, f.Duel.Fields[1].MonsterZone[0], terror) != 0) return false;
            }
            return true;
        });
        Check("Mind coverage allows Cat above Mind but blocks our matching activation after resolution", () =>
        {
            ClientCard mind, terror;
            var f = MindDeclaration(out mind, out terror);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone, 1);
            if (!f.Bot.OnPreActivate(cat)) return false;
            ResolveMind(f);
            if (f.Bot.OnPreActivate(cat) || !f.Bot.OnPreActivate(terror)) return false;
            f.Duel.Player = 0; f.Duel.Turn++; f.Bot.OnNewTurn();
            return f.Bot.OnPreActivate(cat);
        });
        Check("Mind coverage does not block Imperm against a different priority target", () =>
        {
            ClientCard mind, terror;
            var f = MindDeclaration(out mind, out terror);
            ResolveMind(f);
            OpposingCard(f, 14878871, CardLocation.MonsterZone, 1);
            var imperm = f.Card(C.Imperm, CardLocation.SpellZone, 2);
            imperm.Position = (int)CardPosition.FaceDownDefence;
            return RespondTo(f, f.Duel.Fields[1].MonsterZone[0], imperm) == 0;
        });
        Check("Mind coverage expires on the next turn even with Mind still face up", () =>
        {
            ClientCard mind, terror;
            var f = MindDeclaration(out mind, out terror);
            ResolveMind(f);
            f.Duel.Turn++; f.Duel.Player = 0; f.Bot.OnNewTurn();
            return RespondTo(f, f.Duel.Fields[1].MonsterZone[0], terror) == 0;
        });
    }

    private static void MindChecks()
    {
        Check("Mind Scan 130444: hold on Fighter while Rabbit and World develop, before Cat is found", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3;
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Box, CardLocation.MonsterZone, 1);
            OpposingCard(f, 44618916, CardLocation.MonsterZone);
            if (f.Handler("MindEffect", mind, C.Mind * 16 + 1)) return false;
            f.Card(C.Cat, CardLocation.MonsterZone, 2);
            if (f.Handler("MindEffect", mind, C.Mind * 16 + 1)) return false;
            OpposingCard(f, C.Ash, CardLocation.Hand);
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1) &&
                f.Bot.OnAnnounceCard(new List<int> { 44618916, C.Ash }) == C.Ash;
        });
        Check("Mind Scan saves Fighter for a real Amazoness battle, never a direct attack", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.Phase = DuelPhase.BattleStep;
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            var fighter = OpposingCard(f, 44618916, CardLocation.MonsterZone);
            f.Duel.Fields[0].BattlingMonster = f.Card(C.Box, CardLocation.MonsterZone);
            if (f.Handler("MindEffect", mind, C.Mind * 16 + 1)) return false;
            f.Duel.Fields[1].BattlingMonster = fighter;
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1) &&
                f.Bot.OnAnnounceCard(new[] { C.Blue, 44618916 }) == 44618916;
        });
        Check("Mind Scan preempts a revealed search, excluding names already on the chain", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            var table = OpposingCard(f, C.Table, CardLocation.Hand);
            OpposingCard(f, C.Cat, CardLocation.Hand);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(table, 1, 0));
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1) &&
                f.Bot.OnAnnounceCard(new[] { C.Table, C.Cat }) == C.Cat;
        });
        Check("Mind Scan can stop a revealed opening spell in Standby before it enters the chain", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1; f.Duel.Phase = DuelPhase.Standby;
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            f.Card(C.Ultimate, CardLocation.MonsterZone);
            OpposingCard(f, C.Table, CardLocation.Hand);
            OpposingCard(f, C.Raigeki, CardLocation.Hand);
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1) &&
                f.Bot.OnAnnounceCard(new[] { C.Table, C.Raigeki }) == C.Raigeki;
        });
        Check("Mind Scan lets an offered Cat remove the only starter, but uses Mind without Cat", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            f.Card(C.World, CardLocation.SpellZone, 5);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone);
            OpposingCard(f, C.Rabbit, CardLocation.MonsterZone);
            if (f.AI.OnSelectChain(new[] { mind, cat }, new[] { C.Mind * 16 + 1, C.Cat * 16 + 1 },
                new[] { false, false }) != 1) return false;
            f.ClearChain();
            return f.AI.OnSelectChain(new[] { mind }, new[] { C.Mind * 16 + 1 }, new[] { false }) == 0 &&
                f.Bot.OnAnnounceCard(new[] { C.Rabbit, C.Blue }) == C.Rabbit;
        });
        Check("Mind Scan protects the back row from a live sweep before a routine search", () =>
        {
            var f = new Fixture();
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            f.Card(C.World, CardLocation.SpellZone, 5);
            OpposingCard(f, C.Ash, CardLocation.Hand);
            OpposingCard(f, 27533198, CardLocation.MonsterZone);
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1) &&
                f.Bot.OnAnnounceCard(new[] { C.Ash, 27533198 }) == 27533198;
        });
        Check("Mind Scan ignores attack alone, unknown hands and unplayable Imperm", () =>
        {
            var f = new Fixture();
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            OpposingCard(f, 10000000, CardLocation.MonsterZone);
            f.Duel.Fields[1].Hand.Add(new ClientCard(0, CardLocation.Hand, 0, 0));
            OpposingCard(f, C.Imperm, CardLocation.Hand);
            return !f.Handler("MindEffect", mind, C.Mind * 16 + 1);
        });
        Check("Mind Scan chooses a starter on the opposing turn over Veiler or a large body", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            OpposingCard(f, 97268402, CardLocation.Hand);
            OpposingCard(f, 10000000, CardLocation.MonsterZone);
            OpposingCard(f, C.Rabbit, CardLocation.MonsterZone, 1);
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1) &&
                f.Bot.OnAnnounceCard(new[] { 97268402, 10000000, C.Rabbit }) == C.Rabbit;
        });
        Check("Mind Scan skips a spent hard once per turn and reconsiders next turn", () =>
        {
            var f = new Fixture();
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            var ash = OpposingCard(f, C.Ash, CardLocation.Hand);
            f.Bot.OnChaining(1, ash); f.ClearChain();
            if (f.Handler("MindEffect", mind, C.Mind * 16 + 1)) return false;
            f.Bot.OnNewTurn();
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1);
        });
        Check("Mind Scan reselects among legal names when the preferred one is excluded", () =>
        {
            var f = new Fixture();
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            OpposingCard(f, Baronne, CardLocation.MonsterZone);
            OpposingCard(f, C.Ash, CardLocation.Hand);
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1) &&
                f.Bot.OnAnnounceCard(new[] { C.Blue, C.Ash }) == C.Ash;
        });
    }

    private static void ControlChecks()
    {
        Check("143718: Bookmark into Cat, tribute Georgius, make Ultimate and recover Terror", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.MainPhase.CanBattlePhase = true;
            f.Duel.Fields[0].LifePoints = 5900;
            f.Set("_destructionSearchNegated", true);
            f.Set("_worldSearches", 1);
            f.Card(C.Destruction, CardLocation.MonsterZone, 1);
            f.Card(C.World, CardLocation.SpellZone, 5);
            foreach (int id in new[] { C.World, C.World, C.Box, C.Cat, C.Rabbit, C.Table, C.Table })
                f.Card(id, CardLocation.Grave);
            f.Card(C.Magician, CardLocation.Removed);
            f.Card(C.Fuwalos, CardLocation.Hand);
            f.Card(C.Bifrost, CardLocation.Hand);
            var old = f.Card(C.Blue, CardLocation.Grave);
            var terror = f.Card(C.Terror, CardLocation.Grave);
            var boss = OpposingCard(f, Georgius, CardLocation.MonsterZone, 5);
            typeof(ClientCard).GetProperty("Attack").SetValue(boss, 3400, null);
            OpposingCard(f, InstantKillDance, CardLocation.MonsterZone);
            OpposingCard(f, DragonNecromancer, CardLocation.MonsterZone, 1);
            OpposingCard(f, 23965033, CardLocation.MonsterZone, 2);
            if (f.Search(C.Table, C.Cannon, C.Blue, C.Bookmark, C.Table) != C.Bookmark) return false;
            var book = f.Card(C.Bookmark, CardLocation.SpellZone);
            if (!f.Handler("StarterSearch", book, 0)) return false;
            f.Chain(book, 0);
            var offers = new[] { C.Rabbit, C.Eyes, C.Blue, C.Cannon, C.Cat }
                .Select(id => f.Card(id, CardLocation.Deck, 0, false)).ToList();
            if (f.Bot.OnSelectCard(offers, 1, 1, HintMsg.AddToHand, false).Single().Id != C.Cat) return false;
            f.ClearChain();
            f.Duel.Fields[0].SpellZone[0] = null;
            if (!f.Handler("SummonCat", f.Card(C.Cat, CardLocation.Hand, 0, false), -1,
                ExecutorType.Summon)) return false;
            f.Set("_normalUsed", true);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone);
            if (!f.Handler("CatEffect", cat, C.Cat * 16 + 1)) return false;
            f.Chain(cat, C.Cat * 16 + 1);
            var targets = f.Duel.Fields[1].GetMonsters().Concat(new[] { cat }).ToList();
            if (f.Bot.OnSelectCard(targets, 1, 1, HintMsg.Release, false).Single() != boss) return false;
            f.Duel.Fields[1].MonsterZone[5] = null;
            offers.RemoveAll(c => c.IsCode(C.Eyes));
            if (f.Bot.OnSelectCard(offers, 1, 1, HintMsg.SpSummon, false).Single().Id != C.Blue) return false;
            f.ClearChain();
            var blue = f.Card(C.Blue, CardLocation.MonsterZone, 2);
            f.Bot.OnMove(blue, 0, (int)CardLocation.Deck, 0, (int)CardLocation.MonsterZone);
            var u = f.Card(C.Ultimate, CardLocation.Extra);
            f.Duel.MainPhase.SpecialSummonableCards.Add(u);
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.SpSummon)
                return false;
            var picks = f.Bot.OnSelectFusionMaterial(new[] { cat, old, blue }, 3, 3);
            if (picks == null || picks.Count != 3) return false;
            f.Duel.Fields[0].MonsterZone[0] = f.Duel.Fields[0].MonsterZone[2] = null;
            f.Duel.Fields[0].Graveyard.Remove(old);
            f.Bot.OnSpSummoned();
            var ultimate = f.Card(C.Ultimate, CardLocation.MonsterZone);
            if (!f.Handler("RecoverUltimate", ultimate, C.Ultimate * 16 + 1)) return false;
            f.Chain(ultimate, C.Ultimate * 16 + 1);
            return f.Bot.OnSelectCard(f.Duel.Fields[0].Graveyard, 1, 1, HintMsg.AddToHand, false)
                .Single() == terror;
        });
        Check("A spent field still favors Rabbit with a Cat follow-up or Box recycle", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3;
            f.Card(C.Magician, CardLocation.Removed);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.World, CardLocation.Grave);
            OpposingCard(f, Georgius, CardLocation.MonsterZone);
            if (f.Search(C.Bookmark, C.Cat, C.Rabbit) != C.Rabbit) return false;
            f.Card(C.World, CardLocation.Grave);
            if (f.Search(C.Bookmark, C.Cat, C.Rabbit) != C.Cat) return false;
            f.Card(C.Box, CardLocation.MonsterZone);
            if (f.Search(C.Bookmark, C.Cat, C.Rabbit) != C.Rabbit) return false;
            f.Set("_worldSearches", 3);
            f.Card(C.Cat, CardLocation.Hand);
            return f.Search(C.World, C.Cat, C.Rabbit) == C.Rabbit;
        });
        Check("Control keeps an unused Cat or a spent Cat without Terror backup", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.MainPhase.CanBattlePhase = true;
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Cat, CardLocation.MonsterZone);
            f.Card(C.Blue, CardLocation.Grave);
            f.Card(C.Blue, CardLocation.Hand);
            f.Set("_catUsed", true);
            if ((bool)f.Call("ControlFusion")) return false;
            f.Card(C.Terror, CardLocation.Grave);
            f.Set("_catUsed", false);
            return !(bool)f.Call("ControlFusion");
        });
        Check("123127: before battle use Table for the missing Blue and keep Cat through Ultimate", () =>
        {
            ClientCard blue;
            var f = FreshBlue(out blue);
            var main = f.Duel.MainPhase;
            f.Duel.Fields[0].LifePoints = 7600;
            f.Card(C.Fuwalos, CardLocation.Hand);
            f.Card(C.Box, CardLocation.Grave); f.Card(C.Terror, CardLocation.Grave);
            f.Card(C.Eyes, CardLocation.Grave); f.Card(C.Mind, CardLocation.Grave);
            f.Card(C.Table, CardLocation.Grave); f.Card(C.Bookmark, CardLocation.Removed);
            f.Card(C.World, CardLocation.Grave); f.Card(C.World, CardLocation.Grave);
            foreach (int code in new[] { 27420823, 27533198 })
            {
                int zone = code == 27420823 ? 1 : 2;
                var enemy = f.Card(code, CardLocation.MonsterZone, zone, false);
                enemy.Controller = 1; f.Duel.Fields[1].MonsterZone[zone] = enemy;
            }
            var table = f.Card(C.Table, CardLocation.Hand);
            f.Offer(table, 0);
            var ip = f.Card(C.Masquerena, CardLocation.Extra, 0, false);
            var ultimate = f.Card(C.Ultimate, CardLocation.Extra, 1, false);
            main.SpecialSummonableCards.Add(ip); main.SpecialSummonableCards.Add(ultimate);
            if ((int)f.Call("DirectDamage") != 0 ||
                f.AI.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.Activate) return false;
            f.Chain(table, 0);
            var target = f.Card(C.Blue, CardLocation.Deck, 0, false);
            var offered = new List<ClientCard> { f.Card(C.Bookmark, CardLocation.Deck, 0, false), target };
            if (f.Bot.OnSelectCard(offered, 1, 1, HintMsg.AddToHand, false).Single() != target) return false;
            f.ClearChain();
            main.ActivableIndexes.Clear(); main.ActivableCards.Clear(); main.ActivableDescs.Clear();
            f.Duel.Fields[0].Hand.Remove(table); f.Duel.Fields[0].Graveyard.Add(table);
            var second = f.Card(C.Blue, CardLocation.Hand);
            if (f.AI.OnSelectIdleCmd(main).Action != MainPhaseAction.MainAction.SpSummon) return false;
            var cards = f.Duel.Fields[0].GetMonsters().Concat(new[] { second }).ToList();
            var pick = f.Bot.OnSelectFusionMaterial(cards, 3, 3);
            return pick != null && pick.Count == 3 && pick.Contains(blue) && pick.Contains(second) &&
                pick.Any(c => c.IsCode(C.Rabbit));
        });
        Check("Do not spend Table for a second Blue without an Ultimate offer or spare Rabbit", () =>
        {
            ClientCard blue;
            var f = FreshBlue(out blue);
            if ((bool)f.Call("CanCompleteControlFusion")) return false;
            f.Duel.MainPhase.SpecialSummonableCards.Add(f.Card(C.Ultimate, CardLocation.Extra, 0, false));
            f.Offer(f.Duel.Fields[0].MonsterZone[0], C.Rabbit * 16 + 2);
            if ((bool)f.Call("CanCompleteControlFusion")) return false;
            f.Duel.MainPhase.ActivableIndexes.Clear(); f.Duel.MainPhase.ActivableCards.Clear(); f.Duel.MainPhase.ActivableDescs.Clear();
            f.Card(C.Blue, CardLocation.Removed);
            return !(bool)f.Call("CanCompleteControlFusion");
        });
        Check("A Table search for the first Blue needs two other valid materials", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.MainPhase.CanBattlePhase = true;
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Cat, CardLocation.MonsterZone); f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            f.Card(C.Box, CardLocation.Grave);
            if ((bool)f.Call("CanCompleteControlFusion")) return false;
            f.Card(C.Magician, CardLocation.Grave);
            return (bool)f.Call("CanCompleteControlFusion");
        });
        Check("New Blue cannot attack through Ultimate, but can attack next turn", () =>
        {
            ClientCard blue;
            var f = FreshBlue(out blue);
            f.Card(C.Ultimate, CardLocation.MonsterZone, 3);
            if ((int)f.Call("DirectDamage") != 5600 || (bool)f.Call("ReadyAttack", blue)) return false;
            f.Bot.OnNewTurn();
            return (int)f.Call("DirectDamage") == 8600 && (bool)f.Call("ReadyAttack", blue);
        });
        Check("A blocked Rabbit and a fresh Blue do not justify an empty Battle Phase", () =>
        {
            ClientCard blue;
            var f = FreshBlue(out blue);
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.ToEndPhase) return false;
            f.Duel.Fields[1].MonsterZone[0] = null;
            return f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action == MainPhaseAction.MainAction.ToBattlePhase;
        });
        Check("A fresh Blue does not delay I:P when Rabbit cannot attack profitably", () =>
        {
            ClientCard blue;
            var f = FreshBlue(out blue);
            f.Duel.MainPhase.SpecialSummonableCards.Add(f.Card(C.Masquerena, CardLocation.Extra, 0, false));
            return f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action == MainPhaseAction.MainAction.SpSummon;
        });
        Check("20261219 turn 3: recycle both Blues and spent Rabbit, keep live Cat", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.MainPhase.CanBattlePhase = true;
            f.Card(C.Magician, CardLocation.Removed); f.Card(C.Warlock, CardLocation.Hand);
            f.Card(C.World, CardLocation.SpellZone, 5); f.Card(C.Table, CardLocation.Grave);
            f.Card(C.Eyes, CardLocation.Grave); f.Set("_catUsed", true);
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone, 1);
            var blue = f.Card(C.Blue, CardLocation.MonsterZone, 2);
            var grave = f.Card(C.Blue, CardLocation.Grave);
            f.Bot.OnMove(blue, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
            var ultimate = f.Card(C.Ultimate, CardLocation.Extra, 0, false);
            f.Duel.MainPhase.SpecialSummonableCards.Add(ultimate);
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.SpSummon)
                return false;
            var choices = new List<ClientCard> { cat, grave, rabbit, blue };
            for (int i = 0; i < 3; i++)
            {
                var pick = f.Bot.OnSelectCard(choices, 1, 1, HintMsg.FusionMaterial, false);
                if (pick == null || pick.Count != 1 || pick[0] == cat || !choices.Remove(pick[0])) return false;
            }
            return choices.Single() == cat && f.Search(C.Ultimate, C.Table, C.Eyes, C.World) == C.Eyes;
        });
        Check("Control does not consume Rabbit with a useful placement remaining", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.MainPhase.CanBattlePhase = true;
            f.Card(C.Warlock, CardLocation.Grave);
            f.Card(C.World, CardLocation.SpellZone, 5);
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Cat, CardLocation.MonsterZone, 1);
            f.Card(C.Blue, CardLocation.Hand); f.Card(C.Blue, CardLocation.Grave);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(rabbit);
            f.Duel.MainPhase.ActivableDescs.Add(C.Rabbit * 16 + 2);
            return !f.Handler("SummonUltimate", f.Card(C.Ultimate, CardLocation.Extra), -1, ExecutorType.SpSummon);
        });
        Check("Live FTK takes priority over control Fusion and Link", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.World, CardLocation.SpellZone, 5); f.Card(C.Table, CardLocation.Grave);
            f.Card(C.Rabbit, CardLocation.MonsterZone); f.Card(C.Cat, CardLocation.MonsterZone, 1);
            f.Card(C.Blue, CardLocation.Hand); f.Card(C.Blue, CardLocation.MonsterZone, 2);
            var u = f.Card(C.Ultimate, CardLocation.Extra);
            return (bool)f.Call("Ftk") && !f.Handler("BattleUltimate", u, -1, ExecutorType.SpSummon) &&
                !f.Handler("SummonUltimate", u, -1, ExecutorType.SpSummon) &&
                !f.Handler("ControlLink", f.Card(C.Masquerena, CardLocation.Extra), -1, ExecutorType.SpSummon);
        });
        Check("Second Ultimate closes 8000 through a blocker only with battle available", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3;
            f.Card(C.World, CardLocation.SpellZone, 5);
            var old = f.Card(C.Ultimate, CardLocation.MonsterZone);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone, 1);
            var box = f.Card(C.Box, CardLocation.MonsterZone, 2);
            var blue = f.Card(C.Blue, CardLocation.Hand);
            var enemy = f.Card(C.Blue, CardLocation.MonsterZone, 0, false);
            enemy.Controller = 1; f.Duel.Fields[1].MonsterZone[0] = enemy;
            var u = f.Card(C.Ultimate, CardLocation.Extra);
            if (f.Handler("BattleUltimate", u, -1, ExecutorType.SpSummon)) return false;
            f.Duel.MainPhase.CanBattlePhase = true;
            if (!f.Handler("BattleUltimate", u, -1, ExecutorType.SpSummon)) return false;
            var pick = f.Bot.OnSelectFusionMaterial(new List<ClientCard> { old, cat, box, blue }, 3, 3);
            return pick != null && pick.Count == 3 && !pick.Contains(old);
        });
        Check("Control Fusion rejects temporary Toons in the graveyard", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.MainPhase.CanBattlePhase = true;
            f.Duel.Fields[1].LifePoints = 4500;
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Blue, CardLocation.Hand); f.Card(C.Rabbit, CardLocation.Grave);
            f.Card(C.Cat, CardLocation.Grave); f.Card(C.Box, CardLocation.Grave);
            return f.Call("FindBattleFusion", (object)null) == null;
        });
        Check("Blue-Eyes attacks require 500 LP per copy and cannot pay to zero", () =>
        {
            var f = new Fixture();
            f.Card(C.Blue, CardLocation.MonsterZone); f.Card(C.Blue, CardLocation.MonsterZone, 1);
            f.Duel.Fields[0].LifePoints = 500;
            if ((int)f.Call("DirectDamage") != 0) return false;
            f.Duel.Fields[0].LifePoints = 1000;
            return (int)f.Call("DirectDamage") == 3000;
        });
        Check("Recovered Eyes places Mind with Cat established even after revival", () =>
        {
            var f = new Fixture();
            f.Card(C.Magician, CardLocation.Removed); f.Set("_eyesRevived", true);
            f.Card(C.Cat, CardLocation.MonsterZone); f.Card(C.World, CardLocation.SpellZone, 5);
            var eyes = f.Card(C.Eyes, CardLocation.Hand);
            if (!f.Handler("EyesEffect", eyes, C.Eyes * 16)) return false;
            return f.Bot.OnSelectOption(new List<int> { C.Eyes * 16 + 2, C.Eyes * 16 + 1 }) == 1;
        });
        Check("Mind Scan sets from hand, flips when offered and declares a revealed threat", () =>
        {
            var f = new Fixture();
            var mind = f.Card(C.Mind, CardLocation.Hand);
            f.Duel.MainPhase.SpellSetableCards.Add(mind);
            if (f.Handler("MindActivation", mind, 0) ||
                f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.SetSpell) return false;
            f.Duel.Fields[0].Hand.Remove(mind); f.Duel.Fields[0].SpellZone[0] = mind;
            f.Duel.Player = 1; mind.Location = CardLocation.SpellZone;
            mind.Position = (int)CardPosition.FaceDownDefence;
            if (!f.Handler("MindActivation", mind, 0)) return false;
            f.ClearChain(); mind.Position = (int)CardPosition.FaceUpAttack;
            var enemy = f.Card(C.Rabbit, CardLocation.MonsterZone, 0, false);
            enemy.Controller = 1; f.Duel.Fields[1].MonsterZone[0] = enemy;
            f.Duel.CurrentChain.Add(enemy);
            if (f.Handler("MindEffect", mind, C.Mind * 16 + 1)) return false;
            f.ClearChain();
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1) &&
                f.Bot.OnAnnounceCard(new List<int> { C.Blue, C.Rabbit }) == C.Rabbit;
        });
        Check("I:P keeps Cat, then makes S:P after Cat trades", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.Phase = DuelPhase.Main2;
            f.Card(C.Magician, CardLocation.Removed); f.Card(C.World, CardLocation.SpellZone, 5);
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
            var blue = f.Card(C.Blue, CardLocation.MonsterZone, 1);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone, 2);
            var ip = f.Card(C.Masquerena, CardLocation.Extra);
            if (!f.Handler("ControlLink", ip, -1, ExecutorType.SpSummon)) return false;
            var pair = f.Bot.OnSelectCard(new List<ClientCard> { cat, blue, rabbit }, 2, 2, HintMsg.LinkMaterial, false);
            if (pair == null || pair.Count != 2 || pair.Contains(cat)) return false;
            f.Duel.Fields[0].MonsterZone[0] = f.Duel.Fields[0].MonsterZone[1] = null;
            f.Bot.OnSpSummoned(); f.Duel.Player = 1; f.Bot.OnNewTurn();
            ip.Location = CardLocation.MonsterZone; f.Duel.Fields[0].MonsterZone[5] = ip;
            var enemy = f.Card(C.Box, CardLocation.MonsterZone, 0, false);
            enemy.Controller = 1; f.Duel.Fields[1].MonsterZone[0] = enemy;
            if (f.Handler("MasquerenaEffect", ip, C.Masquerena * 16)) return false;
            f.Set("_catUsed", true);
            if (!f.Handler("MasquerenaEffect", ip, C.Masquerena * 16)) return false;
            f.Chain(ip, C.Masquerena * 16);
            var sp = f.Card(C.LittleKnight, CardLocation.Extra);
            var other = f.Card(C.Dharc, CardLocation.Extra);
            var pick = f.Bot.OnSelectCard(new List<ClientCard> { other, sp }, 1, 1, HintMsg.SpSummon, false);
            return pick != null && pick.Single() == sp;
        });
        Check("S:P distinguishes unknown summon trigger from two temporary targets", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            var sp = f.Card(C.LittleKnight, CardLocation.MonsterZone, 5);
            var enemy = f.Card(C.Blue, CardLocation.MonsterZone, 0, false);
            enemy.Controller = 1; f.Duel.Fields[1].MonsterZone[0] = enemy;
            if (f.AI.OnSelectEffectYn(sp, -1)) return false;
            // A later summon on the same chain displaced S:P from LastSummonedCards.
            f.Duel.LastSummonedCards.Add(enemy);
            sp.LastLocation = CardLocation.Extra;
            if (!f.AI.OnSelectEffectYn(sp, -1)) return false;
            var cards = new List<ClientCard> { sp, enemy };
            if (f.Bot.OnSelectCard(cards, 1, 1, HintMsg.Remove, false).Single() != enemy) return false;
            f.ClearChain(); f.Duel.LastChainPlayer = 1;
            if (!f.Handler("LittleKnightEffect", sp, C.LittleKnight * 16 + 1)) return false;
            return f.Bot.OnSelectCard(cards, 1, 1, HintMsg.Remove, false).Single() == sp &&
                f.Bot.OnSelectCard(cards, 1, 1, HintMsg.Remove, false).Single() == enemy;
        });
        Check("Warlock with no burn continuation can use Eyes for Mind Scan", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Warlock, CardLocation.MonsterZone);
            f.Card(C.World, CardLocation.SpellZone, 5);
            var eyes = f.Card(C.Eyes, CardLocation.Hand);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(eyes); f.Duel.MainPhase.ActivableDescs.Add(C.Eyes * 16);
            if (!f.Handler("SpentBurnEyes", eyes, C.Eyes * 16)) return false;
            return f.Bot.OnSelectOption(new List<int> { C.Eyes * 16 + 1, C.Eyes * 16 + 2 }) == 0;
        });
        Check("Available Warlock burn wins before control fallback", () =>
        {
            var f = new Fixture(); f.Route(); f.Duel.Fields[1].LifePoints = 1000;
            f.Card(C.Warlock, CardLocation.MonsterZone);
            var eyes = f.Card(C.Eyes, CardLocation.Hand);
            var table = f.Card(C.Table, CardLocation.Hand);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(table); f.Duel.MainPhase.ActivableDescs.Add(-1);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(eyes); f.Duel.MainPhase.ActivableDescs.Add(C.Eyes * 16);
            return !f.Handler("SpentBurnEyes", eyes, C.Eyes * 16);
        });
        Check("Projected 4500 plus Cannon requires a surviving tribute and summon offer", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.MainPhase.CanBattlePhase = true;
            f.Duel.Fields[1].LifePoints = 5500;
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Blue, CardLocation.Grave);
            // Isolate the burn boundary. An attacking Rabbit can now stay
            // behind while Cannon fuses, which supplies 5600 battle damage.
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
            rabbit.Position = (int)CardPosition.FaceUpDefence;
            f.Card(C.Cat, CardLocation.MonsterZone, 1);
            var u = f.Card(C.Ultimate, CardLocation.Extra);
            if (f.Handler("BattleUltimate", u, -1, ExecutorType.SpSummon)) return false;
            f.Duel.MainPhase.SummonableCards.Add(f.Card(C.Cannon, CardLocation.Hand));
            f.Duel.Fields[1].LifePoints++;
            if (f.Handler("BattleUltimate", u, -1, ExecutorType.SpSummon)) return false;
            f.Duel.Fields[1].LifePoints--;
            return f.Handler("BattleUltimate", u, -1, ExecutorType.SpSummon);
        });
        Check("Dharc needs a useful revealed DARK in the opposing graveyard", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.Phase = DuelPhase.Main2;
            f.Card(C.Warlock, CardLocation.Grave);
            f.Card(C.Rabbit, CardLocation.MonsterZone); f.Card(C.Blue, CardLocation.MonsterZone, 1);
            var dharc = f.Card(C.Dharc, CardLocation.Extra);
            if (f.Handler("ControlLink", dharc, -1, ExecutorType.SpSummon)) return false;
            var dark = f.Card(46986414, CardLocation.Grave, 0, false);
            dark.Controller = 1; f.Duel.Fields[1].Graveyard.Add(dark);
            if (!f.Handler("ControlLink", dharc, -1, ExecutorType.SpSummon)) return false;
            f.Bot.OnSpSummoned(); dharc.Location = CardLocation.MonsterZone;
            if (!f.Handler("DharcEffect", dharc, C.Dharc * 16)) return false;
            var pick = f.Bot.OnSelectCard(new List<ClientCard> { dark }, 1, 1, HintMsg.SpSummon, false);
            return pick != null && pick.Single() == dark;
        });
        Check("Formation threatens the whole Toon board even without a monster target", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Cat, CardLocation.MonsterZone); f.Card(C.Ultimate, CardLocation.MonsterZone, 1);
            var spell = f.Card(Rakshasa, CardLocation.SpellZone, 0, false); spell.Controller = 1;
            f.Duel.CurrentChain.Add(spell); f.Duel.CurrentChainInfo.Add(new ChainInfo(spell, 1, 0));
            f.Duel.SolvingChainIndex = 1;
            if ((int)f.Call("ResetForCurrentChain") != 0) return false;
            for (int i = 0; i < 2; i++)
            {
                var harpie = f.Card(76812113, CardLocation.MonsterZone, i, false);
                harpie.Controller = 1; f.Duel.Fields[1].MonsterZone[i] = harpie;
            }
            return (int)f.Call("ResetForCurrentChain") == C.Ultimate;
        });
    }

    private static Fixture LastWorld(out ClientCard cannon, out ClientCard old)
    {
        var f = new Fixture();
        f.Duel.Turn = 5;
        f.Duel.MainPhase.CanBattlePhase = f.Duel.MainPhase.CanEndPhase = true;
        f.Duel.Fields[0].LifePoints = 800;
        f.Duel.Fields[1].LifePoints = 3500;
        f.Card(C.World, CardLocation.SpellZone, 5);
        f.Card(C.World, CardLocation.Grave);
        f.Card(C.World, CardLocation.Grave);
        f.Set("_worldSearches", 2);
        f.Card(C.Magician, CardLocation.Removed);
        f.Card(C.Fuwalos, CardLocation.Hand);
        f.Card(C.Warlock, CardLocation.Hand);
        cannon = f.Card(C.Cannon, CardLocation.Hand);
        old = f.Card(C.Ultimate, CardLocation.Grave);
        f.Duel.MainPhase.SummonableCards.Add(cannon);
        OpposingCard(f, TriangleEcstasy, CardLocation.MonsterZone);
        OpposingCard(f, Swordmaster, CardLocation.MonsterZone, 2);
        OpposingCard(f, 50277355, CardLocation.MonsterZone, 6);
        return f;
    }

    private static void BattleRecoveryChecks()
    {
        Check("160432: World gets Blue, keeps Cannon and lines up 4500 + 2100 + 1500", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3;
            f.Duel.MainPhase.CanBattlePhase = true;
            f.Set("_destructionSearchNegated", true);
            f.Card(C.Magician, CardLocation.Removed);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.World, CardLocation.Grave); f.Card(C.World, CardLocation.Grave);
            f.Card(C.Box, CardLocation.Hand); f.Card(C.Bifrost, CardLocation.Hand);
            f.Card(C.Fuwalos, CardLocation.Hand);
            var cannon = f.Card(C.Cannon, CardLocation.Hand);
            f.Duel.MainPhase.SummonableCards.Add(cannon);
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
            var mage = f.Card(C.Destruction, CardLocation.MonsterZone, 1);
            var old = f.Card(C.Blue, CardLocation.Grave);
            var wall = OpposingCard(f, InstantKillDance, CardLocation.MonsterZone);
            wall.Position = (int)CardPosition.FaceUpDefence;
            var sheep = OpposingCard(f, 50277355, CardLocation.MonsterZone, 5);
            if (f.Search(C.World, C.Eyes, C.Cat, C.Blue, C.Table) != C.Blue) return false;
            var blue = f.Card(C.Blue, CardLocation.Hand);
            var u = f.Card(C.Ultimate, CardLocation.Extra);
            f.Duel.MainPhase.SpecialSummonableCards.Add(u);
            f.Duel.Fields[1].LifePoints = 8101;
            if (f.Handler("BattleUltimate", u, -1, ExecutorType.SpSummon)) return false;
            f.Duel.Fields[1].LifePoints = 8000;
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.SpSummon)
                return false;
            var picked = f.Bot.OnSelectFusionMaterial(new[] { cannon, rabbit, blue, old }, 3, 3);
            if (picked == null || picked.Count != 3 || picked.Contains(cannon)) return false;
            f.Bot.OnSpSummoned();
            f.Duel.Fields[0].Hand.Remove(blue);
            f.Duel.Fields[0].Graveyard.Remove(old);
            var ultimate = f.Card(C.Ultimate, CardLocation.MonsterZone);
            if (!(bool)f.Call("BattleLethal")) return false;
            f.Duel.Phase = DuelPhase.BattleStart;
            ultimate.Attacked = true;
            f.Duel.Fields[1].LifePoints = 3500;
            var defenders = new[] { wall, sheep };
            if (f.Bot.OnSelectAttackTarget(mage, defenders) == null ||
                f.AI.OnSelectCard(defenders, 1, 1, HintMsg.AttackTarget, false).Single() != sheep) return false;
            f.Duel.Phase = DuelPhase.Main2;
            f.Duel.Fields[1].LifePoints = 1501;
            if (f.Handler("SummonCannonLethal", cannon, -1, ExecutorType.Summon)) return false;
            f.Duel.Fields[1].LifePoints = 1400;
            return f.Handler("SummonCannonLethal", cannon, -1, ExecutorType.Summon);
        });
        Check("Battle damage excludes defense, hidden cards and a second hit on one target", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3;
            var mage = f.Card(C.Destruction, CardLocation.MonsterZone);
            f.Card(C.Destruction, CardLocation.MonsterZone, 1);
            var sheep = OpposingCard(f, 50277355, CardLocation.MonsterZone, 5);
            var wall = OpposingCard(f, InstantKillDance, CardLocation.MonsterZone);
            wall.Position = (int)CardPosition.FaceUpDefence;
            var attackers = f.Duel.Fields[0].GetMonsters();
            mage.RealPower = 123; sheep.RealPower = 456;
            if ((int)f.Call("BattleDamage", attackers, true) != 2100 ||
                mage.RealPower != 123 || sheep.RealPower != 456) return false;
            sheep.Position = (int)CardPosition.FaceDownDefence;
            return (int)f.Call("BattleDamage", attackers, true) == 0;
        });
        Check("140802: World searches Blue before Rabbit and spends Cannon for direct lethal", () =>
        {
            ClientCard cannon, old;
            var f = LastWorld(out cannon, out old);
            f.Chain(f.Duel.Fields[0].SpellZone[5], C.World * 16 + 1);
            var offered = new[] { C.Rabbit, C.Cat, C.Bookmark, C.Table, C.Blue }
                .Select(id => f.Card(id, CardLocation.Deck, 0, false)).ToList();
            if (f.Bot.OnSelectCard(offered, 1, 1, HintMsg.AddToHand, false).Single().Id != C.Blue) return false;
            f.ClearChain();
            var blue = f.Card(C.Blue, CardLocation.Hand);
            f.Duel.MainPhase.SpecialSummonableCards.Add(f.Card(C.Ultimate, CardLocation.Extra));
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.SpSummon)
                return false;
            var pool = new List<ClientCard> { old, cannon, blue };
            while (pool.Count > 0)
            {
                var pick = f.Bot.OnSelectCard(pool, 1, 1, HintMsg.FusionMaterial, false);
                if (pick == null || pick.Count != 1 || !pool.Remove(pick[0])) return false;
            }
            return true;
        });
        Check("World rejects missing material, unavailable battle and double-counted Cannon damage", () =>
        {
            ClientCard cannon, old;
            var f = LastWorld(out cannon, out old);
            f.Duel.MainPhase.CanBattlePhase = false;
            if (f.Search(C.World, C.Rabbit, C.Blue) != C.Rabbit) return false;
            f.Duel.MainPhase.CanBattlePhase = true;
            f.Duel.Fields[1].LifePoints = 4501;
            if (f.Search(C.World, C.Rabbit, C.Blue) != C.Rabbit) return false;
            f.Card(C.Blue, CardLocation.Hand);
            var ultimate = f.Card(C.Ultimate, CardLocation.Extra);
            if (f.Handler("BattleUltimate", ultimate, -1, ExecutorType.SpSummon)) return false;
            f.Duel.Fields[1].LifePoints = 3500;
            f.Duel.Fields[0].Graveyard.Remove(old);
            return !f.Handler("BattleUltimate", ultimate, -1, ExecutorType.SpSummon);
        });
        Check("An attacking Rabbit can survive the fusion for exactly 5600, with no extra burn", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.MainPhase.CanBattlePhase = true;
            f.Card(C.World, CardLocation.SpellZone, 5);
            var blue = f.Card(C.Blue, CardLocation.Grave);
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone, 1);
            var cannon = f.Card(C.Cannon, CardLocation.Hand);
            f.Duel.MainPhase.SummonableCards.Add(cannon);
            var u = f.Card(C.Ultimate, CardLocation.Extra);
            f.Duel.Fields[1].LifePoints = 5601;
            if (f.Handler("BattleUltimate", u, -1, ExecutorType.SpSummon)) return false;
            f.Duel.Fields[1].LifePoints = 5600;
            if (!f.Handler("BattleUltimate", u, -1, ExecutorType.SpSummon)) return false;
            var picked = f.Bot.OnSelectFusionMaterial(new[] { rabbit, blue, cat, cannon }, 3, 3);
            return picked != null && picked.Count == 3 && !picked.Contains(rabbit);
        });
        Check("Battle fusion keeps Cannon if a spare material also closes the game", () =>
        {
            ClientCard cannon, old;
            var f = LastWorld(out cannon, out old);
            var blue = f.Card(C.Blue, CardLocation.Hand);
            var spare = f.Card(C.Blue, CardLocation.Grave);
            if (!f.Handler("BattleUltimate", f.Card(C.Ultimate, CardLocation.Extra), -1,
                ExecutorType.SpSummon)) return false;
            var pick = f.Bot.OnSelectFusionMaterial(new[] { cannon, blue, old, spare }, 3, 3);
            return pick != null && pick.Count == 3 && !pick.Contains(cannon);
        });
        Check("140802: Ultimate dodges a second attack on a generic yes/no prompt", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1; f.Duel.Turn = 4;
            f.Duel.Phase = DuelPhase.BattleStart;
            var u = f.Card(C.Ultimate, CardLocation.MonsterZone);
            f.Duel.Fields[0].UnderAttack = true;
            f.Duel.Fields[0].BattlingMonster = u;
            f.Duel.Fields[1].BattlingMonster = OpposingCard(f, Swordmaster, CardLocation.MonsterZone);
            if (f.AI.OnSelectChain(new[] { u }, new[] { C.Ultimate * 16 + 2 }, new[] { false }) != 0)
                return false;
            f.ClearChain();
            f.Duel.Fields[1].BattlingMonster = OpposingCard(f, TriangleEcstasy, CardLocation.MonsterZone, 1);
            f.Duel.Fields[0].UnderAttack = false;
            if (!f.AI.OnSelectEffectYn(u, -1)) return false;
            f.Duel.Fields[0].BattlingMonster = null;
            if (f.AI.OnSelectEffectYn(u, -1)) return false;
            f.Duel.Fields[0].BattlingMonster = f.Card(C.Warlock, CardLocation.MonsterZone, 1);
            if (f.AI.OnSelectEffectYn(u, -1)) return false;
            f.Duel.Fields[0].BattlingMonster = u;
            f.Duel.Phase = DuelPhase.Main2;
            return !f.AI.OnSelectEffectYn(u, -1);
        });
        Check("140802: Mind covers Necromancer while Cat can remove Swordmaster before Fighter", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1; f.Duel.Turn = 4;
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Ultimate, CardLocation.MonsterZone, 1);
            OpposingCard(f, InstantKillDance, CardLocation.Hand);
            OpposingCard(f, InstantKillDance, CardLocation.MonsterZone);
            OpposingCard(f, Swordmaster, CardLocation.MonsterZone, 2);
            OpposingCard(f, DragonNecromancer, CardLocation.MonsterZone, 5);
            f.Duel.Fields[1].Graveyard.Add(OpposingCard(f, 70612015, CardLocation.Grave));
            if (f.AI.OnSelectChain(new[] { cat, mind }, new[] { C.Cat * 16 + 1, C.Mind * 16 + 1 },
                new[] { false, false }) != 1 ||
                f.Bot.OnAnnounceCard(new[] { InstantKillDance, Swordmaster, DragonNecromancer }) !=
                    DragonNecromancer) return false;
            f.Bot.OnChaining(0, mind);
            f.Chain(mind, C.Mind * 16 + 1);
            f.Bot.OnChaining(0, cat);
            f.Duel.CurrentChain.Add(cat);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(cat, 0, C.Cat * 16 + 1));
            f.Duel.SolvingChainIndex = 2;
            var necromancer = f.Duel.Fields[1].MonsterZone[5];
            var sword = f.Duel.Fields[1].MonsterZone[2];
            var choices = new[] { cat, necromancer, sword };
            if (f.Bot.OnSelectCard(choices, 1, 1, HintMsg.Release, false).Single() != sword) return false;
            var sheep = OpposingCard(f, 50277355, CardLocation.MonsterZone, 6);
            return f.Bot.OnSelectCard(new[] { cat, necromancer, sheep }, 1, 1, HintMsg.Release, false)
                .Single() == sheep;
        });
        Check("Mind prefers a live Swordmaster without Cat and skips a spent Necromancer", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1; f.Duel.Turn = 4;
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            f.Card(C.Ultimate, CardLocation.MonsterZone);
            OpposingCard(f, InstantKillDance, CardLocation.Hand);
            OpposingCard(f, Swordmaster, CardLocation.MonsterZone, 2);
            var necromancer = OpposingCard(f, DragonNecromancer, CardLocation.MonsterZone, 5);
            f.Duel.Fields[1].Graveyard.Add(OpposingCard(f, 70612015, CardLocation.Grave));
            var names = new[] { InstantKillDance, DragonNecromancer, Swordmaster };
            if (!f.Handler("MindEffect", mind, C.Mind * 16 + 1) ||
                f.Bot.OnAnnounceCard(names) != Swordmaster) return false;
            // Re-evaluate from a fresh window after the Fusion effect was used.
            f.ClearChain();
            f.Bot.OnChaining(1, necromancer);
            f.ClearChain();
            f.Duel.Fields[1].MonsterZone[2] = null;
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1) &&
                f.Bot.OnAnnounceCard(names) == InstantKillDance;
        });
        Check("Mind distinguishes Swordmaster's summon trigger from its spent quick negate", () =>
        {
            foreach (int effect in new[] { 0, 2 })
            {
                var f = new Fixture(); f.Duel.Turn = 3;
                var mind = f.Card(C.Mind, CardLocation.SpellZone);
                f.Card(C.Ultimate, CardLocation.MonsterZone);
                var sword = OpposingCard(f, Swordmaster, CardLocation.MonsterZone);
                var link = new ChainInfo(sword, 1, Swordmaster * 16 + effect);
                if (effect == 2) link.Targets.Add(f.Duel.Fields[0].MonsterZone[0]);
                f.Duel.CurrentChainInfo.Add(link);
                f.Duel.SolvingChainIndex = 1;
                f.Bot.OnChainSolved(1);
                f.ClearChain();
                if (f.Handler("MindEffect", mind, C.Mind * 16 + 1) != (effect == 0)) return false;
            }
            return true;
        });
    }

    private static void TargetOurMonster(Fixture f, ClientCard source, ClientCard target)
    {
        f.Bot.OnChaining(1, source);
        f.Duel.LastChainPlayer = 1;
        f.Duel.CurrentChain.Add(source);
        var link = new ChainInfo(source, 1, 0);
        link.Targets.Add(target);
        f.Duel.CurrentChainInfo.Add(link);
        f.Duel.SolvingChainIndex = 1;
    }

    private static Fixture RabbitBoard(out ClientCard rabbit, out ClientCard world)
    {
        var f = new Fixture(); f.Duel.Turn = 2;
        world = f.Card(C.World, CardLocation.SpellZone, 5);
        rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
        f.Duel.LastSummonPlayer = 0;
        f.Bot.OnSummoning();
        f.Duel.LastSummonedCards.Add(rabbit);
        f.Bot.OnSelectChain(new List<ClientCard>());
        f.Duel.LastSummonedCards.Clear();
        return f;
    }

    private static void ResponseChecks()
    {
        Check("165241: save World on a bounce, replay Rabbit, dodge the later targeted negate", () =>
        {
            foreach (int bounce in new[] { 5059914, 94192409 })
            {
                ClientCard rabbit, world;
                var f = RabbitBoard(out rabbit, out world);
                var negate = OpposingCard(f, bounce == 5059914 ? Swordmaster : 69248256, CardLocation.MonsterZone);
                var spell = OpposingCard(f, bounce, CardLocation.SpellZone);
                TargetOurMonster(f, spell, rabbit);
                if (f.AI.OnSelectEffectYn(world, C.World * 16 + 3)) return false;
                f.ClearChain();
                f.Duel.Fields[0].MonsterZone[0] = null;
                rabbit.Location = CardLocation.Hand;
                f.Duel.Fields[0].Hand.Add(rabbit);
                var one = f.Card(C.OneForOne, CardLocation.Hand);
                f.Offer(one, 0);
                f.Duel.MainPhase.SummonableCards.Add(rabbit);
                if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.Summon)
                    return false;
                f.Duel.Fields[0].Hand.Remove(rabbit);
                rabbit.Location = CardLocation.MonsterZone;
                f.Duel.Fields[0].MonsterZone[0] = rabbit;
                f.Duel.LastSummonPlayer = 0;
                f.Bot.OnSummoning();
                TargetOurMonster(f, negate, rabbit);
                if (!f.AI.OnSelectEffectYn(world, C.World * 16 + 3) ||
                    f.Bot.OnSelectCard(new[] { rabbit }, 1, 1, HintMsg.Remove, false).Single() != rabbit)
                    return false;
                f.ClearChain();
                TargetOurMonster(f, negate, rabbit);
                if (f.AI.OnSelectEffectYn(world, C.World * 16 + 3)) return false;
            }
            return true;
        });
        Check("World replay requires a real extra summon and a useful reason to hold protection", () =>
        {
            ClientCard rabbit, world;
            var f = RabbitBoard(out rabbit, out world);
            var bounce = OpposingCard(f, 94192409, CardLocation.SpellZone);
            TargetOurMonster(f, bounce, rabbit);
            if (!f.AI.OnSelectEffectYn(world, C.World * 16 + 3)) return false;
            f.ClearChain();
            var one = f.Card(C.OneForOne, CardLocation.Hand);
            TargetOurMonster(f, bounce, rabbit);
            if (f.AI.OnSelectEffectYn(world, C.World * 16 + 3)) return false;
            f.ClearChain();
            f.Duel.LastSummonPlayer = 0;
            f.Bot.OnSummoning();
            TargetOurMonster(f, bounce, rabbit);
            if (!f.AI.OnSelectEffectYn(world, C.World * 16 + 3)) return false;
            f.ClearChain();
            f.Duel.Fields[0].MonsterZone[0] = null;
            rabbit.Location = CardLocation.Hand;
            f.Duel.Fields[0].Hand.Add(rabbit);
            f.Offer(one, 0);
            if (f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action != MainPhaseAction.MainAction.Activate)
                return false;
            return f.Bot.OnSelectCard(new[] { rabbit }, 1, 1, HintMsg.ToGrave, false).Single() == rabbit &&
                f.Bot.OnSelectCard(new[] { f.Card(C.Cat, CardLocation.Deck, 0, false) },
                    1, 1, HintMsg.SpSummon, false).Single().Id == C.Cat;
        });
        Check("Cross-deck: World still protects against Book of Moon, removal and opposing-turn returns", () =>
        {
            foreach (int id in new[] { 14087893, 4178474, 94192409 })
            {
                ClientCard rabbit, world;
                var f = RabbitBoard(out rabbit, out world);
                f.Card(C.OneForOne, CardLocation.Hand);
                if (id == 94192409) f.Duel.Player = 1;
                TargetOurMonster(f, OpposingCard(f, id, CardLocation.SpellZone), rabbit);
                if (!f.AI.OnSelectEffectYn(world, C.World * 16 + 3)) return false;
            }
            return true;
        });
        Check("Cross-deck: save Ash on a stocked opening search, answer Branded Fusion", () =>
        {
            foreach (int search in new[] { 32807846, 213326 })
            {
                var f = new Fixture(); f.Duel.Player = 1;
                var ash = f.Card(C.Ash, CardLocation.Hand);
                f.Card(C.Imperm, CardLocation.Hand);
                for (int i = 0; i < 3; i++)
                    f.Duel.Fields[1].Hand.Add(new ClientCard(0, CardLocation.Hand, i, 0));
                var spell = OpposingCard(f, search, CardLocation.SpellZone);
                if (RespondTo(f, spell, ash) != -1) return false;
                f.ClearChain();
                if (RespondTo(f, OpposingCard(f, 44362883, CardLocation.SpellZone), ash) != 0)
                    return false;
                f.ClearChain();
                f.Duel.Fields[1].Hand.Clear();
                if (RespondTo(f, spell, ash) != 0) return false;
            }
            return true;
        });
        Check("Cross-deck: keep the only monster cost for One for One against routine searches", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            var ash = f.Card(C.Ash, CardLocation.Hand);
            f.Card(C.OneForOne, CardLocation.Hand);
            for (int i = 0; i < 3; i++)
                f.Duel.Fields[1].Hand.Add(new ClientCard(0, CardLocation.Hand, i, 0));
            var search = OpposingCard(f, 213326, CardLocation.SpellZone);
            if (RespondTo(f, search, ash) != -1) return false;
            f.ClearChain();
            f.Card(C.Blue, CardLocation.Hand);
            return RespondTo(f, search, ash) == 0;
        });
        Check("Cross-deck: negate an on-summon search instead of spending Ogre to destroy its source", () =>
        {
            foreach (int id in new[] { 70612015, 42940404, 91812341 })
            {
                var f = new Fixture(); f.Duel.Player = 1;
                var monster = OpposingCard(f, id, CardLocation.MonsterZone);
                f.Duel.LastSummonedCards.Add(monster);
                var ogre = f.Card(C.Ogre, CardLocation.Hand);
                var imperm = f.Card(C.Imperm, CardLocation.Hand);
                if (RespondTo(f, monster, ogre, imperm) != 1) return false;
            }
            return true;
        });
        Check("Cross-deck: keep Imperm after an earlier negate, then answer an Extra Deck effect", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            f.Bot.OnChaining(0, f.Card(C.Ash, CardLocation.Grave));
            var imperm = f.Card(C.Imperm, CardLocation.Hand);
            var search = OpposingCard(f, 50720316, CardLocation.MonsterZone);
            f.Duel.LastSummonedCards.Add(search);
            for (int i = 0; i < 3; i++)
                f.Duel.Fields[1].Hand.Add(new ClientCard(0, CardLocation.Hand, i, 0));
            if (RespondTo(f, search, imperm) != -1) return false;
            f.ClearChain();
            return RespondTo(f, OpposingCard(f, 69248256, CardLocation.MonsterZone, 1), imperm) == 0;
        });
        Check("Cross-deck: Mind recognizes Crystal Wing, Shi En and a live two-material Zeus", () =>
        {
            foreach (int id in new[] { 50954680, 29981921, 90448279 })
            {
                var f = new Fixture(); f.Duel.Turn = 3;
                var mind = f.Card(C.Mind, CardLocation.SpellZone);
                f.Card(C.World, CardLocation.SpellZone, 5);
                f.Card(C.Rabbit, CardLocation.MonsterZone);
                var boss = OpposingCard(f, id, CardLocation.MonsterZone);
                if (id == 90448279)
                {
                    boss.RawOverlays.Add(0);
                    if (f.Handler("MindEffect", mind, C.Mind * 16 + 1)) return false;
                    boss.RawOverlays.Add(0);
                }
                OpposingCard(f, C.Ash, CardLocation.Hand);
                if (!f.Handler("MindEffect", mind, C.Mind * 16 + 1) ||
                    f.Bot.OnAnnounceCard(new[] { C.Ash, id }) != id) return false;
            }
            return true;
        });
    }

    private static void ReviewChecks()
    {
        Check("Review: stopped first World search releases Eyes for Mind and Box for control", () =>
        {
            var f = new Fixture(); f.Route(); f.Set("_interrupted", true); f.Set("_worldSearches", 1);
            var world = f.Card(C.World, CardLocation.SpellZone, 5);
            var eyes = f.Card(C.Eyes, CardLocation.Hand);
            var box = f.Card(C.Box, CardLocation.Hand);
            f.Card(C.Blue, CardLocation.Hand);
            f.Offer(eyes, C.Eyes * 16); f.Offer(box, C.Box * 16);
            if ((bool)f.Call("Ftk") || !f.Handler("EyesEffect", eyes, C.Eyes * 16)) return false;
            f.ClearChain();
            if (!f.Handler("BoxSummon", box, C.Box * 16)) return false;
            f.ClearChain();
            f.Offer(world, C.World * 16 + 1);
            return (bool)f.Call("Ftk");
        });
        Check("Review: exhausted searches cannot fund Warlock just from deck or grave", () =>
        {
            var f = new Fixture(); f.Route();
            f.Set("_worldSearches", 3);
            f.Card(C.Warlock, CardLocation.Hand);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Table, CardLocation.Grave);
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone, 1);
            f.Offer(cat, C.Cat * 16 + 1);
            if ((bool)f.Call("Ftk") || f.Handler("CatEffect", cat, C.Cat * 16 + 1)) return false;
            var table = f.Card(C.Table, CardLocation.Hand);
            f.Offer(table, 0);
            return (bool)f.Call("Ftk") && f.Handler("CatEffect", cat, C.Cat * 16 + 1);
        });
        Check("Review: reachable Magician search still preserves burn after third World", () =>
        {
            var f = new Fixture(); f.Route();
            f.Set("_worldSearches", 3);
            f.Card(C.Warlock, CardLocation.Hand);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Cat, CardLocation.MonsterZone, 1);
            f.Card(C.Terror, CardLocation.Hand);
            return (bool)f.Call("Ftk");
        });
        Check("Review: last Table finds live Terror only on partial burn without a Blue pair", () =>
        {
            for (int mode = 0; mode < 4; mode++)
            {
                var f = new Fixture();
                f.Set("_bookmarkUsed", true);
                f.Set("_worldSearches", 3);
                f.Duel.Fields[1].LifePoints = mode == 1 ? 1000 : 5000;
                f.Card(C.World, CardLocation.SpellZone, 5);
                f.Card(C.Warlock, CardLocation.MonsterZone);
                f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
                if (mode == 2) f.Card(C.Blue, CardLocation.Grave);
                f.Card(C.Table, CardLocation.Grave);
                f.Card(C.Table, CardLocation.Grave);
                var table = f.Card(C.Table, CardLocation.Hand);
                f.Offer(table, 0);
                if (!f.Handler("TryBurnPlan", table, 0)) return false;
                f.Bot.OnChaining(0, table);
                f.Chain(table, 0);
                var cards = new List<ClientCard> { f.Card(C.Blue, CardLocation.Deck, 0, false) };
                if (mode != 3) cards.Add(f.Card(C.Terror, CardLocation.Deck, 0, false));
                var pick = f.Bot.OnSelectCard(cards, 1, 1, HintMsg.AddToHand, false);
                if (pick == null || pick.Single().Id != (mode == 0 ? C.Terror : C.Blue)) return false;
            }
            return true;
        });
        Check("Review: replace negated World but keep a functioning field", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 6;
            var field = f.Card(C.World, CardLocation.SpellZone, 5);
            var hand = f.Card(C.World, CardLocation.Hand);
            f.Offer(field, C.World * 16 + 1); f.Offer(hand, 0);
            if (!(bool)f.Call("WorldUp") || f.Handler("WorldEffect", hand, 0)) return false;
            typeof(ClientCard).GetProperty("Disabled").SetValue(field, 1, null);
            if ((bool)f.Call("WorldUp")) return false;
            var action = f.AI.OnSelectIdleCmd(f.Duel.MainPhase);
            return action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1;
        });
        Check("Review: Mind preempts live equip removal before a continuous search", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1; f.Duel.Phase = DuelPhase.Draw;
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            var search = OpposingCard(f, 39568067, CardLocation.SpellZone, 0);
            var equip = OpposingCard(f, 38745520, CardLocation.SpellZone, 1);
            equip.SetEquipTarget(OpposingCard(f, 89631139, CardLocation.MonsterZone));
            if (!f.Handler("MindEffect", mind, C.Mind * 16 + 1) ||
                f.Bot.OnAnnounceCard(new[] { search.Id, equip.Id }) != equip.Id) return false;
            f.ClearChain();
            TargetOurMonster(f, equip, mind);
            f.Bot.OnChainSolved(1);
            f.ClearChain();
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1) &&
                f.Bot.OnAnnounceCard(new[] { search.Id, equip.Id }) == search.Id;
        });
        Check("Review: ignore set, disabled, activation-only and unmet equip effects", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            var search = OpposingCard(f, 39568067, CardLocation.SpellZone);
            search.Position = (int)CardPosition.FaceDownDefence;
            OpposingCard(f, 57103969, CardLocation.SpellZone, 1);
            var equip = OpposingCard(f, 38745520, CardLocation.SpellZone, 2);
            equip.SetEquipTarget(OpposingCard(f, C.Ash, CardLocation.MonsterZone));
            var field = OpposingCard(f, 72283691, CardLocation.SpellZone, 5);
            typeof(ClientCard).GetProperty("Disabled").SetValue(field, 1, null);
            return !f.Handler("MindEffect", mind, C.Mind * 16 + 1);
        });
        Check("Review: continuous trap requires its visible monster before Mind names it", () =>
        {
            var f = new Fixture();
            var mind = f.Card(C.Mind, CardLocation.SpellZone);
            var trap = OpposingCard(f, 14393464, CardLocation.SpellZone);
            if (f.Handler("MindEffect", mind, C.Mind * 16 + 1)) return false;
            OpposingCard(f, 16360142, CardLocation.MonsterZone);
            return f.Handler("MindEffect", mind, C.Mind * 16 + 1) &&
                f.Bot.OnAnnounceCard(new[] { C.Ash, trap.Id }) == trap.Id;
        });
        Check("Review: without World I:P uses idle Cat for S:P, preserving Cat when World works", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.Player = 1;
            var cat = f.Card(C.Cat, CardLocation.MonsterZone);
            var ip = f.Card(C.Masquerena, CardLocation.MonsterZone, 5);
            var enemy = OpposingCard(f, C.Box, CardLocation.MonsterZone);
            if (RespondTo(f, enemy, cat, ip) != 1) return false;
            f.Chain(ip, C.Masquerena * 16);
            var sp = f.Card(C.LittleKnight, CardLocation.Extra, 0, false);
            if (f.Bot.OnSelectCard(new[] { f.Card(C.Dharc, CardLocation.Extra, 0, false), sp },
                1, 1, HintMsg.SpSummon, false).Single() != sp) return false;
            f.ClearChain();
            f.Card(C.World, CardLocation.SpellZone, 5);
            return RespondTo(f, enemy, cat, ip) == 0;
        });
        Check("Review: Cat escapes targeting without World by tributing itself only when needed", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            var cat = f.Card(C.Cat, CardLocation.MonsterZone);
            var removal = OpposingCard(f, 4178474, CardLocation.SpellZone);
            if (RespondTo(f, removal, cat) != -1) return false;
            f.ClearChain();
            f.Duel.ChainTargets.Add(cat);
            if (RespondTo(f, removal, cat) != 0) return false;
            f.Chain(cat, C.Cat * 16 + 1);
            var blue = f.Card(C.Blue, CardLocation.Deck, 0, false);
            return f.Bot.OnSelectCard(new[] { f.Card(C.Rabbit, CardLocation.MonsterZone, 1), cat },
                1, 1, HintMsg.Release, false).Single() == cat &&
                f.Bot.OnSelectCard(new[] { f.Card(C.Box, CardLocation.Deck, 0, false), blue },
                1, 1, HintMsg.SpSummon, false).Single() == blue;
        });
    }

    private static void Run()
    {
        ReviewChecks();
        ResponseChecks();
        BattleRecoveryChecks();
        RabbitRecoveryChecks();
        MindChecks();
        MindCoverageChecks();
        ControlChecks();
        Check("20261206 231329: negated Destruction search exits impossible burn route and restores Cat", () =>
        {
            var f = new Fixture(); f.Route();
            f.Set("_pureLine", true); f.Set("_catUsed", true);
            f.Set("_normalUsed", true); f.Set("_worldSearches", 3);
            f.Set("_rabbitPlacements", 2);
            f.Card(C.World, CardLocation.Grave);
            f.Card(C.World, CardLocation.Grave);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            var destruction = f.Card(C.Destruction, CardLocation.MonsterZone, 2);
            f.Card(C.Magician, CardLocation.Removed);
            var cat = f.Card(C.Cat, CardLocation.Grave);
            f.Card(C.Blue, CardLocation.Grave);
            f.Card(C.Blue, CardLocation.Hand);
            f.Card(C.Ogre, CardLocation.Hand);
            var table = f.Card(C.Table, CardLocation.Hand);
            var book = f.Card(C.Bookmark, CardLocation.Hand);
            var eyes = f.Card(C.Eyes, CardLocation.Hand);
            f.Chain(destruction, -1); f.Duel.NegatedChainIndexList.Add(1);
            f.Bot.OnChainSolved(1); f.ClearChain();
            if ((bool)f.Call("Ftk")) return false;
            if (!f.Handler("EyesEffect", eyes, C.Eyes * 16)) return false;
            var selected = f.Bot.OnSelectCard(new List<ClientCard> { cat }, 1, 1, HintMsg.AddToHand, false);
            if (selected == null || selected.Count != 1 || selected[0] != cat) return false;
            f.Duel.Fields[0].Hand.Remove(eyes);
            f.Duel.Fields[0].Graveyard.Add(eyes);
            f.Duel.Fields[0].Graveyard.Remove(cat);
            f.Duel.Fields[0].MonsterZone[3] = cat;
            if (f.Handler("StarterSearch", table, -1)) return false;
            if (!f.Handler("StarterSearch", book, -1)) return false;
            if (f.Search(C.Bookmark, C.Box, C.Mind, C.Terror, C.Cat) != C.Box) return false;
            var box = f.Card(C.Box, CardLocation.Hand);
            return f.Handler("BoxSummon", box, C.Box * 16);
        });
        Check("20261206: drawn Warlock is still accessible after negated search", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Destruction, CardLocation.MonsterZone);
            f.Card(C.Warlock, CardLocation.Hand);
            f.Set("_destructionSearchNegated", true);
            return !(bool)f.Call("DestructionSearchBlocked") &&
                f.Handler("SummonWarlock", f.Card(C.Warlock, CardLocation.Hand, 0, false),
                    -1, ExecutorType.SpSummon);
        });
        Check("20261206: intact Destruction route is not classified as blocked", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Destruction, CardLocation.MonsterZone);
            return !(bool)f.Call("DestructionSearchBlocked");
        });
        Check("Coverage rescue: first turn remains untouched", () =>
        {
            var f = new Fixture();
            return !(bool)f.Call("RescueWindow");
        });
        Check("Coverage rescue: World and hand starters protect existing engine", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3;
            f.Card(C.World, CardLocation.SpellZone, 5);
            if ((bool)f.Call("RescueWindow")) return false;
            var g = new Fixture(); g.Duel.Turn = 3;
            g.Card(C.Table, CardLocation.Hand);
            return !(bool)g.Call("RescueWindow");
        });
        Check("Coverage rescue: live Cat and Warlock are never sacrificed", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3;
            f.Card(C.Cat, CardLocation.MonsterZone);
            if ((bool)f.Call("RescueResourcesExhausted")) return false;
            var g = new Fixture(); g.Duel.Turn = 3;
            g.Card(C.Warlock, CardLocation.MonsterZone);
            return !(bool)g.Call("RescueResourcesExhausted");
        });
        Check("Coverage rescue: Rabbit is not material while World remains in Deck", () =>
        {
            var f = new Fixture();
            return !(bool)f.Call("RescueMaterial", f.Card(C.Rabbit, CardLocation.MonsterZone));
        });
        Check("Coverage rescue: two stranded Rabbits can make Tornado against backrow", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3;
            for (int i = 0; i < 3; i++) f.Card(C.World, CardLocation.Removed);
            var a = f.Card(C.Rabbit, CardLocation.MonsterZone);
            var b = f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            var backrow = f.Card(C.Imperm, CardLocation.SpellZone, 0, false);
            backrow.Controller = 1; f.Duel.Fields[1].SpellZone[0] = backrow;
            var xyz = f.Card(6983839, CardLocation.Extra, 0, false);
            if (!f.Handler("RescueTornadoSummon", xyz, -1, ExecutorType.SpSummon)) return false;
            var materials = f.Bot.OnSelectCard(new List<ClientCard> { a, b }, 2, 2, HintMsg.XyzMaterial, false);
            return materials != null && materials.Count == 2 && materials.Contains(a) && materials.Contains(b);
        });
        Check("Coverage rescue: avoid Exciton when our backrow would be lost", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3;
            f.Card(C.Imperm, CardLocation.SpellZone);
            var xyz = f.Card(46772449, CardLocation.Extra, 0, false);
            return !f.Handler("RescueExcitonSummon", xyz, -1, ExecutorType.SpSummon);
        });
        // Toon-20261129-194048.log, lines 119-140: Warlock and Bifrost
        // are already held, but Rabbit has just returned and the third
        // World is still in Deck. Test the actual competing summon offer.
        Check("Arena 733195433: spent Bookmark without Box cannot force fixed burn route", () =>
        {
            var f = new Fixture(); f.Route(); f.Set("_pureLine", true);
            f.Set("_bookmarkUsed", true); f.Set("_worldSearches", 2);
            f.Duel.Fields[1].LifePoints = 3000;
            f.Card(C.Warlock, CardLocation.MonsterZone);
            f.Card(C.Ultimate, CardLocation.MonsterZone, 1);
            f.Card(C.Blue, CardLocation.Hand);
            var table = f.Card(C.Table, CardLocation.Hand);
            return !f.Handler("PureBurn", table, -1);
        });
        Check("Arena pure route remains available when Box is present", () =>
        {
            var f = new Fixture(); f.Route(); f.Set("_pureLine", true);
            f.Set("_bookmarkUsed", true);
            f.Card(C.Warlock, CardLocation.MonsterZone);
            f.Card(C.Box, CardLocation.MonsterZone, 1);
            f.Card(C.Blue, CardLocation.Grave);
            return f.Handler("PureBurn", f.Card(C.Table, CardLocation.Hand), -1);
        });
        Check("Arena 733195414: Eyes restores spent Cat for opponent-turn control", () =>
        {
            var f = new Fixture(); f.Set("_catUsed", true);
            f.Set("_normalUsed", true); f.Set("_worldSearches", 1);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Blue, CardLocation.Hand); f.Card(C.Magician, CardLocation.Hand);
            var cat = f.Card(C.Cat, CardLocation.Grave);
            var eyes = f.Card(C.Eyes, CardLocation.Hand);
            if (!f.Handler("EyesEffect", eyes, C.Eyes * 16)) return false;
            var selected = f.Bot.OnSelectCard(new List<ClientCard> { cat }, 1, 1, HintMsg.AddToHand, false);
            return selected != null && selected.Count == 1 && selected[0] == cat;
        });
        Check("200913: Droll must not cancel two active Fuwalos draw effects", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            f.Set("_fuwalosResolved", 2);
            var droll = f.Card(C.Droll, CardLocation.Hand);
            return !f.Handler("DrollOpponent", droll, C.Droll * 16);
        });
        Check("200913: negated Fuwalos does not prevent Droll", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            var fu = f.Card(C.Fuwalos, CardLocation.Grave);
            f.Chain(fu, C.Fuwalos * 16);
            f.Duel.NegatedChainIndexList.Add(1);
            f.Bot.OnChainSolved(1);
            f.ClearChain();
            return f.Handler("DrollOpponent", f.Card(C.Droll, CardLocation.Hand), C.Droll * 16);
        });
        Check("200614: World searches Eyes to recover Rabbit after Judgment", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            f.Set("_normalUsed", true); f.Set("_worldSearches", 1);
            f.Card(C.Rabbit, CardLocation.Grave);
            f.Card(C.Cat, CardLocation.Hand); f.Card(C.Blue, CardLocation.Hand);
            f.Card(C.World, CardLocation.SpellZone, 5);
            return f.Search(C.World, C.Blue, C.Eyes, C.Box) == C.Eyes;
        });
        Check("200614: Eyes recovers Rabbit despite burn candidate flag", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2; f.Route();
            f.Set("_normalUsed", true);
            var rabbit = f.Card(C.Rabbit, CardLocation.Grave);
            var blue = f.Card(C.Blue, CardLocation.Grave);
            var eyes = f.Card(C.Eyes, CardLocation.Hand);
            f.Card(C.Cat, CardLocation.Hand);
            f.Card(C.World, CardLocation.SpellZone, 5);
            if (!f.Handler("EyesEffect", eyes, C.Eyes * 16)) return false;
            var picked = f.Bot.OnSelectCard(new List<ClientCard> { blue, rabbit }, 1, 1, HintMsg.AddToHand, false);
            return picked != null && picked.Count == 1 && picked[0] == rabbit;
        });
        Check("200614: One for One may summon drawn Cat with Blue discard when Rabbit is unavailable", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2; f.Set("_normalUsed", true);
            f.Card(C.Rabbit, CardLocation.Grave);
            f.Card(C.Cat, CardLocation.Hand);
            var blue = f.Card(C.Blue, CardLocation.Hand);
            f.Card(C.World, CardLocation.SpellZone, 5);
            return f.Handler("OneForOne", f.Card(C.OneForOne, CardLocation.Hand), -1) &&
                (int)f.Call("OneForOneCostScore", blue) > 0;
        });
        Check("200614: Cat can establish Rabbit without an existing Rabbit on field", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2; f.Route();
            f.Set("_normalUsed", true); f.Set("_worldSearches", 1);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Rabbit, CardLocation.Grave);
            f.Card(C.Blue, CardLocation.Hand);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone);
            return f.Handler("CatEffect", cat, C.Cat * 16 + 1);
        });
        Check("195602: Veiler interruption permits Magician World bridge instead of waiting for Rabbit", () =>
        {
            var f = new Fixture();
            f.Set("_interrupted", true); f.Set("_worldSearches", 1);
            f.Set("_rabbitPlacements", 1); f.Set("_catUsed", true);
            f.Set("_myCardScripts", true);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Cat, CardLocation.Grave);
            f.Card(C.Table, CardLocation.Hand); f.Card(C.Table, CardLocation.Grave);
            f.Card(C.Terror, CardLocation.Hand);
            var magician = f.Card(C.Magician, CardLocation.MonsterZone, 1);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(magician);
            f.Duel.MainPhase.ActivableDescs.Add(C.Magician * 16 + 1);
            return !f.Handler("SummonDestruction", f.Card(C.Destruction, CardLocation.Extra), -1, ExecutorType.SpSummon) &&
                f.Handler("MagicianEffect", magician, C.Magician * 16 + 1) &&
                f.Search(C.Magician, C.Table, C.World, C.Bookmark) == C.World;
        });
        Check("195602: preserve second Magician activation for Cannon once Blue is available", () =>
        {
            var f = new Fixture();
            f.Set("_interrupted", true); f.Set("_magicianWorldBridge", true);
            f.Set("_magicianUses", 1); f.Set("_worldSearches", 2);
            f.Set("_myCardScripts", true); f.Set("_catUsed", true);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Blue, CardLocation.Hand); f.Card(C.Table, CardLocation.Hand);
            var magician = f.Card(C.Magician, CardLocation.MonsterZone, 1);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(magician);
            f.Duel.MainPhase.ActivableDescs.Add(C.Magician * 16);
            return !f.Handler("SummonDestruction", f.Card(C.Destruction, CardLocation.Extra), -1, ExecutorType.SpSummon) &&
                f.Handler("MagicianEffect", magician, C.Magician * 16);
        });
        Check("195602: active Circle is not disrupted by returning another Circle from GY", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            var circle = f.Card(52155219, CardLocation.SpellZone, 0, false); circle.Controller = 1;
            var old = f.Card(52155219, CardLocation.Grave, 0, false); old.Controller = 1;
            f.Duel.Fields[1].Graveyard.Add(old);
            f.Duel.CurrentChain.Add(circle);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(circle, 1, 0));
            f.Duel.LastChainPlayer = 1; f.Duel.LastChainLocation = CardLocation.SpellZone;
            return f.Call("FindBoxInterruptTarget") == null;
        });
        Check("195602: Box targets the actual Spinny reviving from GY, not higher ATK Wolf", () =>
        {
            var f = new Fixture(); f.Duel.Player = 1;
            var spinny = f.Card(52277807, CardLocation.Grave, 0, false); spinny.Controller = 1;
            var wolf = f.Card(87871125, CardLocation.Grave, 1, false); wolf.Controller = 1;
            f.Duel.Fields[1].Graveyard.Add(spinny); f.Duel.Fields[1].Graveyard.Add(wolf);
            f.Duel.CurrentChain.Add(spinny);
            f.Duel.CurrentChainInfo.Add(new ChainInfo(spinny, 1, 52277807 * 16 + 1));
            f.Duel.LastChainPlayer = 1; f.Duel.LastChainLocation = CardLocation.Grave;
            var box = f.Card(C.Box, CardLocation.MonsterZone);
            if (!f.Handler("BoxGraveEffect", box, C.Box * 16 + 1)) return false;
            var picked = f.Bot.OnSelectCard(new List<ClientCard> { wolf, spinny }, 1, 1, HintMsg.ToDeck, false);
            return picked != null && picked.Count == 1 && picked[0] == spinny;
        });
        Check("194048: do not banish Magician while returned Rabbit can place third World", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            f.Set("_worldSearches", 2); f.Set("_rabbitPlacements", 1);
            f.Set("_catUsed", true);
            f.Card(C.World, CardLocation.Grave);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Warlock, CardLocation.Hand);
            f.Card(C.Bifrost, CardLocation.Hand); f.Card(C.Bifrost, CardLocation.Hand);
            f.Card(C.Imperm, CardLocation.Hand);
            f.Card(C.Cat, CardLocation.Grave);
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Magician, CardLocation.MonsterZone, 1);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(rabbit);
            f.Duel.MainPhase.ActivableDescs.Add(C.Rabbit * 16 + 2);
            var destruction = f.Card(C.Destruction, CardLocation.Extra);
            f.Duel.MainPhase.SpecialSummonableCards.Add(destruction);
            return !f.Handler("SummonDestruction", destruction, -1, ExecutorType.SpSummon) &&
                f.Handler("RabbitEffect", rabbit, C.Rabbit * 16 + 2);
        });
        Check("194048: wait for third World search, obtain Blue before Destruction", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            f.Set("_worldSearches", 2); f.Set("_rabbitPlacements", 2);
            f.Set("_catUsed", true);
            f.Card(C.World, CardLocation.Grave); f.Card(C.World, CardLocation.Grave);
            var world = f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Warlock, CardLocation.Hand); f.Card(C.Bifrost, CardLocation.Hand);
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Magician, CardLocation.MonsterZone, 1);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(world);
            f.Duel.MainPhase.ActivableDescs.Add(C.World * 16 + 1);
            return !f.Handler("SummonDestruction", f.Card(C.Destruction, CardLocation.Extra), -1, ExecutorType.SpSummon) &&
                f.Handler("WorldEffect", world, C.World * 16 + 1) &&
                f.Search(C.World, C.Blue, C.Table, C.Box) == C.Blue;
        });
        Check("194048: Blue is discard for Magician before Warlock already in hand", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            f.Set("_worldSearches", 3); f.Set("_rabbitPlacements", 2);
            f.Set("_catUsed", true); f.Set("_myCardScripts", true);
            f.Card(C.Warlock, CardLocation.Hand); f.Card(C.Bifrost, CardLocation.Hand);
            f.Card(C.Blue, CardLocation.Hand);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            var magician = f.Card(C.Magician, CardLocation.MonsterZone, 1);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(magician);
            f.Duel.MainPhase.ActivableDescs.Add(C.Magician * 16 + 1);
            return !f.Handler("SummonDestruction", f.Card(C.Destruction, CardLocation.Extra), -1, ExecutorType.SpSummon) &&
                f.Handler("MagicianEffect", magician, C.Magician * 16 + 1) &&
                f.Search(C.Magician, C.Table, C.Bookmark, C.Terror) == C.Table;
        });
        Check("194048: Destruction allowed after setup and actual search complete", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            f.Set("_worldSearches", 3); f.Set("_rabbitPlacements", 2);
            f.Set("_catUsed", true); f.Set("_magicianSearched", true);
            f.Set("_magicianUses", 1);
            f.Card(C.Warlock, CardLocation.Hand); f.Card(C.Bifrost, CardLocation.Hand);
            f.Card(C.Blue, CardLocation.Grave); f.Card(C.Table, CardLocation.Hand);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Magician, CardLocation.MonsterZone, 1);
            return f.Handler("SummonDestruction", f.Card(C.Destruction, CardLocation.Extra), -1, ExecutorType.SpSummon);
        });
        Check("194048: no Bifrost cost while free Rabbit search is offered", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            f.Set("_worldSearches", 2); f.Set("_rabbitPlacements", 1);
            f.Card(C.Warlock, CardLocation.MonsterZone);
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            f.Card(C.World, CardLocation.SpellZone, 5);
            var bifrost = f.Card(C.Bifrost, CardLocation.Hand);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(rabbit);
            f.Duel.MainPhase.ActivableDescs.Add(C.Rabbit * 16 + 2);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(bifrost);
            f.Duel.MainPhase.ActivableDescs.Add(C.Bifrost * 16);
            return !(bool)f.Call("BurnOffered", new BP.Step { Action = BP.Kind.Bifrost }) &&
                !f.Handler("BurnFieldSpell", bifrost, C.Bifrost * 16);
        });
        Check("194048: Box cannot blindly recycle Table without fusion or search access", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            f.Set("_pureLine", true); f.Set("_worldSearches", 3);
            f.Card(C.Warlock, CardLocation.MonsterZone);
            f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            var box = f.Card(C.Box, CardLocation.MonsterZone, 2);
            f.Card(C.World, CardLocation.SpellZone, 5);
            for (int i = 0; i < 3; i++) f.Card(C.Table, CardLocation.Grave);
            return !f.Handler("PureBurn", box, C.Box * 16 + 1) &&
                !f.Handler("BoxGraveEffect", box, C.Box * 16 + 1);
        });
        Check("194048: Box may recycle when Blue, Rabbit and Box enable recovery", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            f.Set("_pureLine", true); f.Set("_worldSearches", 3);
            f.Card(C.Warlock, CardLocation.MonsterZone);
            f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            var box = f.Card(C.Box, CardLocation.MonsterZone, 2);
            f.Card(C.Blue, CardLocation.Grave);
            f.Card(C.World, CardLocation.SpellZone, 5);
            for (int i = 0; i < 3; i++) f.Card(C.Table, CardLocation.Grave);
            return f.Handler("PureBurn", box, C.Box * 16 + 1);
        });
        Check("Published #43: Rabbit alone is a burn candidate with three Tables", () =>
        {
            var f = new Fixture(); f.Card(C.Rabbit, CardLocation.Hand);
            return (bool)f.Call("Ftk") &&
                (bool)typeof(ToonExecutor).GetField("_pureLine", Flags).GetValue(f.Bot);
        });
        Check("192522: Table opens World before Cat spends its hard OPT", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            f.Card(C.Warlock, CardLocation.Hand);
            var table = f.Card(C.Table, CardLocation.Hand);
            var cat = f.Card(C.Cat, CardLocation.Hand);
            f.Card(C.Cat, CardLocation.Hand);
            f.Card(C.Ash, CardLocation.Hand); f.Card(C.Magician, CardLocation.Hand);
            f.Offer(table, 0);
            f.Duel.MainPhase.SummonableCards.Add(cat);
            return f.AI.OnSelectIdleCmd(f.Duel.MainPhase).Action == MainPhaseAction.MainAction.Activate &&
                f.Search(C.Table, C.World, C.Bookmark, C.Table) == C.World;
        });
        Check("192522: first World searches Rabbit instead of another Cat or Blue", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Warlock, CardLocation.Hand); f.Card(C.Magician, CardLocation.Hand);
            f.Card(C.Cat, CardLocation.Hand);
            return f.Search(C.World, C.Rabbit, C.Blue, C.Cat) == C.Rabbit;
        });
        Check("Cat cannot consume its effect on own chain or after hard OPT", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            var cat = f.Card(C.Cat, CardLocation.MonsterZone);
            var world = f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            f.Chain(world, C.World * 16 + 1);
            if (f.Handler("CatEffect", cat, C.Cat * 16 + 1)) return false;
            f.ClearChain(); f.Set("_catUsed", true);
            return !f.Handler("CatEffect", cat, C.Cat * 16 + 1);
        });
        Check("Published #43: one Blue in GY plus Rabbit and Box is enough for Ultimate", () =>
        {
            var f = new Fixture(); f.Set("_pureLine", true); f.Set("_pureBoxRecycles", 2);
            f.Card(C.Warlock, CardLocation.MonsterZone);
            f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            f.Card(C.Box, CardLocation.MonsterZone, 2);
            f.Card(C.Blue, CardLocation.Grave); f.Card(C.Table, CardLocation.Grave);
            return f.Handler("PureBurn", f.Card(C.Ultimate, CardLocation.Extra), -1, ExecutorType.SpSummon);
        });
        Check("Published #43: 3 Tables plus Bookmark and Box twice, then Ultimate recovery twice", () =>
        {
            var b = BurnFixture(8000);
            b.Extra = 3; b.Add(BP.F, BP.World, 1);
            b.Add(BP.F, BP.Rabbit, 1); b.Add(BP.G, BP.Blue, 1);
            b.Add(BP.H, BP.Table, 1); b.Add(BP.D, BP.Table, 2);
            b.Add(BP.D, BP.Book, 1); b.Add(BP.D, BP.Box, 1);
            b.Add(BP.D, BP.Blue, 1); b.Add(BP.D, BP.Terror, 1);
            b.Add(BP.D, BP.World, 1);
            var p = BP.Plan(b, x => true);
            Console.WriteLine(p == null ? "no prediction" : p.Line);
            return p != null && p.Lethal && !p.Line.Contains("CannonFinish");
        });
        Check("Pure burn: three Table copies, Bookmark and four recoveries can reach 8000 without Cannon", () =>
        {
            var b = BurnFixture(8000);
            b.Extra = 3;
            b.Add(BP.H, BP.Table, 1); b.Add(BP.D, BP.Table, 2);
            b.Add(BP.D, BP.Book, 3); b.Add(BP.G, BP.Blue, 2);
            b.Add(BP.F, BP.Rabbit, 1); b.Add(BP.D, BP.Box, 1);
            b.Add(BP.G, BP.Cat, 1); b.Add(BP.D, BP.Eyes, 1);
            b.Add(BP.F, BP.World, 1); b.Add(BP.D, BP.World, 1);
            b.Add(BP.D, BP.Terror, 1); b.Add(BP.D, BP.Magician, 1);
            var p = BP.Plan(b, x => true);
            Console.WriteLine(p == null ? "no prediction" : p.Line);
            return p != null && p.Lethal && p.Remaining == 0 && !p.Line.Contains("CannonFinish");
        });
        Check("Pure burn: recovered Table is useful even with LP below hypothetical tribute damage", () =>
        {
            var b = BurnFixture(1000);
            b.Add(BP.F, BP.Ultimate, 1); b.Add(BP.G, BP.Table, 1);
            b.Add(BP.D, BP.Terror, 1); b.UltimateReady = true;
            var p = BP.Plan(b, x => true);
            return p != null && p.Lethal && p.First.Action == BP.Kind.Recover;
        });
        Check("Table can fetch another Table and terminal Terror, both burn", () =>
        {
            var b = BurnFixture(2000);
            b.Add(BP.H, BP.Table, 1); b.Add(BP.D, BP.Table, 1); b.Add(BP.D, BP.Terror, 1);
            var p = BP.Plan(b, x => true);
            return p != null && p.Lethal && p.First.Target == BP.Table;
        });
        Check("Bookmark hard OPT is honored even with two copies in hand", () =>
        {
            var b = BurnFixture(2000);
            b.Add(BP.H, BP.Book, 2); b.Add(BP.D, BP.World, 2);
            var p = BP.Plan(b, x => true);
            return p != null && !p.Lethal && p.Remaining == 1000;
        });
        Check("Pure burn: Terraforming and Bifrost are both actual fuel", () =>
        {
            var b = BurnFixture(2000);
            b.Add(BP.H, BP.Terra, 1); b.Add(BP.H, BP.Bifrost, 1);
            b.Add(BP.D, BP.World, 2); b.Extra = 3; b.BifrostCost = true;
            var p = BP.Plan(b, x => true);
            return p != null && p.Lethal;
        });
        Check("Bifrost cannot be counted without the required Extra Deck cost", () =>
        {
            var b = BurnFixture(1000);
            b.Add(BP.H, BP.Bifrost, 1); b.Add(BP.D, BP.World, 1);
            b.Extra = 3;
            var p = BP.Plan(b, x => true);
            return p == null || !p.Lethal;
        });
        Check("One for One burns without deck search under Droll", () =>
        {
            var b = BurnFixture(1000); b.SearchAllowed = false; b.SpareMonsterCost = 1;
            b.Add(BP.H, BP.One, 1); b.Add(BP.D, BP.Cat, 1);
            var p = BP.Plan(b, x => true);
            return p != null && p.Lethal && p.First.Action == BP.Kind.OneForOne;
        });
        Check("Drawn Cannon: normal summon then finish from actual two bodies", () =>
        {
            var b = BurnFixture(1000); b.NormalAvailable = true;
            b.Add(BP.H, BP.Cannon, 1);
            var p = BP.Plan(b, x => true);
            return p != null && p.Lethal && p.First.Action == BP.Kind.CannonSummon;
        });
        Check("Root action must be offered by the duel", () =>
        {
            var b = BurnFixture(1000);
            b.Add(BP.H, BP.Table, 1); b.Add(BP.D, BP.Terror, 1);
            return BP.Plan(b, x => false) == null;
        });
        Check("Opponent body can become Cat tribute and preserve the bot's own body count", () =>
        {
            var b = BurnFixture(1500); b.EnemyBodies = 1;
            b.Add(BP.F, BP.Cat, 1); b.Add(BP.H, BP.Cannon, 1);
            var p = BP.Plan(b, x => true);
            return p != null && p.Lethal && p.First.Action == BP.Kind.CatSummon &&
                p.First.Target == BP.Cannon && p.First.Tribute == -1;
        });
        Check("Evil Box returns a spent Table and searches can burn it again", () =>
        {
            var b = BurnFixture(1000); b.BoxReady = true; b.WorldReady = true;
            b.Add(BP.F, BP.Box, 1); b.Add(BP.F, BP.World, 1);
            b.Add(BP.G, BP.Table, 1); b.Add(BP.D, BP.Terror, 1);
            var p = BP.Plan(b, x => true);
            return p != null && p.Lethal && p.First.Action == BP.Kind.BoxRecycle;
        });
        Check("Warlock establishment does not require Cannon on field", () =>
        {
            var f = new Fixture();
            f.Card(C.Magician, CardLocation.MonsterZone);
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Table, CardLocation.Hand);
            f.Card(C.Cannon, CardLocation.Hand);
            f.Set("_magicianSearched", true);
            return f.Handler("SummonDestruction", f.Card(C.Destruction, CardLocation.Extra), -1, ExecutorType.SpSummon);
        });
        foreach (int[] hand in new[]
        {
            new[] { C.Rabbit, C.Blue, C.Ash, C.Imperm, C.Ogre },
            new[] { C.Rabbit, C.Table, C.Terror, C.Ash, C.Imperm },
            new[] { C.Rabbit, C.Bookmark, C.Terror, C.Ash, C.Imperm },
            new[] { C.Rabbit, C.Box, C.Terror, C.Ash, C.Imperm },
            new[] { C.Rabbit, C.OneForOne, C.Ash, C.Imperm, C.Ogre }
        })
        {
            Check("Guide opening candidate " + string.Join(",", hand), () =>
            {
                var f = new Fixture();
                foreach (int id in hand) f.Card(id, CardLocation.Hand);
                return (bool)f.Call("Ftk");
            });
        }
        Check("180506 battle plus Main2 Cannon finish at 8000 LP", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3;
            f.Duel.MainPhase.CanBattlePhase = true;
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Ultimate, CardLocation.MonsterZone, 0);
            f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            f.Card(C.Box, CardLocation.MonsterZone, 2);
            var cannon = f.Card(C.Cannon, CardLocation.Hand);
            f.Duel.MainPhase.SummonableCards.Add(cannon);
            return (int)f.Call("DirectDamage") == 7900 && (bool)f.Call("BattleLethal");
        });
        Check("First turn never enters battle", () =>
        {
            var f = new Fixture();
            f.Duel.MainPhase.CanBattlePhase = true;
            f.Duel.Fields[1].LifePoints = 100;
            f.Card(C.Ultimate, CardLocation.MonsterZone, 0);
            return !(bool)f.Call("BattleLethal");
        });
        Check("319 replay opening classifies FTK", () =>
        {
            var f = new Fixture();
            foreach (int id in new[] { C.Imperm, C.Cat, C.Fuwalos, C.Rabbit, C.Ogre })
                f.Card(id, CardLocation.Hand);
            return (bool)f.Call("Ftk");
        });
        Check("319 going second retains burn route", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 2;
            f.Card(C.Rabbit, CardLocation.Hand); f.Card(C.Cat, CardLocation.Hand);
            return (bool)f.Call("Ftk");
        });
        Check("318 first World finds Cat when Blue is in hand", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Rabbit, CardLocation.MonsterZone); f.Card(C.Blue, CardLocation.Hand);
            return f.Search(C.World, C.Cat, C.Blue, C.Table) == C.Cat;
        });
        Check("324 Cat cannot consume itself before Rabbit and World", () =>
        {
            var f = new Fixture(); f.Route();
            var cat = f.Card(C.Cat, CardLocation.MonsterZone);
            f.Card(C.Rabbit, CardLocation.Hand);
            return !f.Handler("CatEffect", cat, C.Cat * 16 + 1);
        });
        Check("320 first Magician search takes Bookmark when Table is held", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Table, CardLocation.Removed); f.Card(C.Table, CardLocation.Removed); // Limited-list fixture
            f.Card(C.Table, CardLocation.Hand);
            f.Card(C.Magician, CardLocation.MonsterZone);
            return f.Search(C.Magician, C.Terror, C.Bookmark) == C.Bookmark;
        });
        Check("320/321 first Table finds missing Blue if Bookmark held", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Warlock, CardLocation.MonsterZone);
            f.Card(C.Blue, CardLocation.Grave); f.Card(C.Bookmark, CardLocation.Hand);
            return f.Search(C.Table, C.Blue, C.Bookmark, C.Table) == C.Blue;
        });
        Check("322 Bookmark finds missing Blue when Box held", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Warlock, CardLocation.MonsterZone);
            f.Card(C.Blue, CardLocation.Grave); f.Card(C.Box, CardLocation.Hand);
            return f.Search(C.Bookmark, C.Blue, C.Box, C.Terror) == C.Blue;
        });
        Check("No premature Ultimate before Box", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Warlock, CardLocation.MonsterZone);
            f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            f.Card(C.Blue, CardLocation.Grave); f.Card(C.Blue, CardLocation.Grave);
            f.Card(C.Table, CardLocation.Grave);
            return !f.Handler("SummonUltimate", f.Card(C.Ultimate, CardLocation.Extra), -1, ExecutorType.SpSummon);
        });
        Check("Rabbit chooses place despite shifted label", () =>
        {
            var f = new Fixture(); f.Route();
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Chain(rabbit, C.Rabbit * 16 + 2);
            return f.Bot.OnSelectOption(new List<int> { 573, C.Rabbit * 16 + 7 }) == 1;
        });
        Check("319 first World takes Blue when Cat is in hand", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Rabbit, CardLocation.MonsterZone);
            f.Card(C.Cat, CardLocation.Hand);
            return f.Search(C.World, C.Blue, C.Cat, C.Eyes, C.Table, C.Terror) == C.Blue;
        });
        Check("live reset desc 116699155 accepts Rabbit on Cat chain", () =>
        {
            var f = new Fixture(); f.Route();
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone, 1);
            var world = f.Card(C.World, CardLocation.SpellZone, 5);
            f.Chain(cat, 1166744577);
            if (!f.AI.OnSelectEffectYn(world, 116699155)) return false;
            var pick = f.Bot.OnSelectCard(new List<ClientCard> { cat, rabbit }, 1, 1, HintMsg.Remove, false);
            return pick != null && pick.Count == 1 && pick[0] == rabbit;
        });
        Check("Project Ignis combined Magician chooses search", () =>
        {
            var f = new Fixture(); f.Route();
            f.Set("_rabbitPlacements", 2); f.Set("_worldSearches", 2);
            f.Card(C.Blue, CardLocation.Hand);
            f.Card(C.Blue, CardLocation.Hand);
            var magician = f.Card(C.Magician, CardLocation.MonsterZone);
            return f.Handler("MagicianEffect", magician, C.Magician * 16) &&
                f.Bot.OnSelectOption(new List<int> { C.Magician * 16 + 1, C.Magician * 16 + 2 }) == 1;
        });
        Check("MyCard split ignition: reject summon first, accept search index 1", () =>
        {
            var f = new Fixture(); f.Route();
            f.Set("_rabbitPlacements", 2); f.Set("_worldSearches", 2);
            f.Card(C.Blue, CardLocation.Hand); f.Card(C.Blue, CardLocation.Hand);
            var magician = f.Card(C.Magician, CardLocation.MonsterZone);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(magician);
            f.Duel.MainPhase.ActivableDescs.Add(C.Magician * 16);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(magician);
            f.Duel.MainPhase.ActivableDescs.Add(C.Magician * 16 + 1);
            return !f.Handler("MagicianEffect", magician, C.Magician * 16) &&
                f.Handler("MagicianEffect", magician, C.Magician * 16 + 1);
        });
        Check("MyCard split ignition: after confirmed search select summon index 0", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Table, CardLocation.Removed); f.Card(C.Table, CardLocation.Removed); // Limited-list fixture
            f.Set("_rabbitPlacements", 2); f.Set("_worldSearches", 2);
            f.Set("_myCardScripts", true); f.Set("_magicianUses", 1); f.Set("_magicianSearched", true);
            f.Card(C.Blue, CardLocation.Hand); f.Card(C.Table, CardLocation.Hand);
            var magician = f.Card(C.Magician, CardLocation.MonsterZone);
            return !f.Handler("MagicianEffect", magician, C.Magician * 16 + 1) &&
                f.Handler("MagicianEffect", magician, C.Magician * 16);
        });
        Check("175529 opening preserves Eyes and Bookmark for burn", () =>
        {
            var f = new Fixture();
            f.Card(C.Blue, CardLocation.Hand);
            var eyes = f.Card(C.Eyes, CardLocation.Hand);
            f.Card(C.Table, CardLocation.Hand);
            f.Card(C.Bookmark, CardLocation.Hand);
            f.Card(C.Fuwalos, CardLocation.Hand);
            return !f.Handler("EyesEffect", eyes, C.Eyes * 16) &&
                f.Search(C.Table, C.World, C.Table, C.Bookmark) == C.World;
        });
        Check("175529 search-started route remains FTK with World already active", () =>
        {
            var f = new Fixture();
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Rabbit, CardLocation.Hand);
            f.Card(C.Blue, CardLocation.Hand);
            f.Card(C.Eyes, CardLocation.Hand);
            f.Card(C.Bookmark, CardLocation.Hand);
            return (bool)f.Call("Ftk");
        });
        Check("actual Deck-to-Hand move confirms Magician search", () =>
        {
            var f = new Fixture(); f.Route();
            f.Set("_magicianPending", true);
            var magician = f.Card(C.Magician, CardLocation.MonsterZone);
            f.Chain(magician, C.Magician * 16 + 1);
            var table = f.Card(C.Table, CardLocation.Hand);
            f.Bot.OnMove(table, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Hand);
            return (bool)typeof(ToonExecutor).GetField("_magicianSearched", Flags).GetValue(f.Bot);
        });
        Check("Three-Table route saves the World reset during Magician search", () =>
        {
            var f = new Fixture(); f.Route(); f.Set("_magicianUses", 1);
            var magician = f.Card(C.Magician, CardLocation.MonsterZone);
            var world = f.Card(C.World, CardLocation.SpellZone, 5);
            f.Chain(magician, C.Magician * 16 + 1);
            return !f.AI.OnSelectEffectYn(world, 116699155);
        });
        Check("Limited Table route accepts Magician reset before first search resolves", () =>
        {
            var f = new Fixture(); f.Route(); f.Set("_magicianUses", 1);
            f.Card(C.Table, CardLocation.Removed);
            f.Card(C.Table, CardLocation.Removed);
            var magician = f.Card(C.Magician, CardLocation.MonsterZone);
            var world = f.Card(C.World, CardLocation.SpellZone, 5);
            f.Chain(magician, C.Magician * 16 + 1);
            if (!f.AI.OnSelectEffectYn(world, 116699155)) return false;
            var pick = f.Bot.OnSelectCard(new List<ClientCard> { magician }, 1, 1, HintMsg.Remove, false);
            return pick != null && pick.Count == 1 && pick[0] == magician;
        });
        Check("first Magician search takes Table", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Magician, CardLocation.MonsterZone);
            return f.Search(C.Magician, C.Table, C.Bookmark, C.Terror) == C.Table;
        });
        Check("second Magician selects Cannon mode, not another search", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Table, CardLocation.Removed); f.Card(C.Table, CardLocation.Removed); // Limited-list fixture
            f.Set("_rabbitPlacements", 2); f.Set("_worldSearches", 2);
            f.Set("_magicianUses", 1); f.Set("_magicianSearched", true);
            f.Card(C.Blue, CardLocation.Hand); f.Card(C.Table, CardLocation.Hand);
            var magician = f.Card(C.Magician, CardLocation.MonsterZone);
            return f.Handler("MagicianEffect", magician, C.Magician * 16) &&
                f.Bot.OnSelectOption(new List<int> { C.Magician * 16 + 1, C.Magician * 16 + 2 }) == 0;
        });
        Check("Destruction waits for an offered Magician search, not arbitrary activation count", () =>
        {
            var f = new Fixture(); f.Route(); f.Set("_magicianUses", 1);
            var magician = f.Card(C.Magician, CardLocation.MonsterZone);
            f.Card(C.Cannon, CardLocation.MonsterZone, 1);
            f.Card(C.Table, CardLocation.Hand); f.Card(C.Blue, CardLocation.Hand);
            f.Duel.MainPhase.ActivableIndexes.Add(f.Duel.MainPhase.ActivableCards.Count);
            f.Duel.MainPhase.ActivableCards.Add(magician);
            f.Duel.MainPhase.ActivableDescs.Add(C.Magician * 16 + 1);
            return !f.Handler("SummonDestruction", f.Card(C.Destruction, CardLocation.Extra), -1, ExecutorType.SpSummon);
        });
        Check("Warlock first Table takes Bookmark, not Terror", () =>
        {
            var f = new Fixture(); f.Route();
            f.Card(C.Warlock, CardLocation.MonsterZone);
            f.Card(C.Blue, CardLocation.Grave); f.Card(C.Blue, CardLocation.Grave);
            return f.Search(C.Table, C.Bookmark, C.Table, C.World, C.Terror) == C.Bookmark;
        });
        Check("Warlock Bookmark takes Box", () =>
        {
            var f = new Fixture(); f.Route(); f.Card(C.Warlock, CardLocation.MonsterZone);
            return f.Search(C.Bookmark, C.Box, C.Blue, C.Terror) == C.Box;
        });
        Check("first contact selects two Blue and Rabbit, keeps Box and Cannon", () =>
        {
            var f = new Fixture(); f.Route(); f.Card(C.Warlock, CardLocation.MonsterZone);
            var blue1 = f.Card(C.Blue, CardLocation.Grave); var blue2 = f.Card(C.Blue, CardLocation.Grave);
            var rabbit = f.Card(C.Rabbit, CardLocation.MonsterZone, 1);
            var box = f.Card(C.Box, CardLocation.MonsterZone, 2);
            var cannon = f.Card(C.Cannon, CardLocation.MonsterZone, 3);
            var pick = (IList<ClientCard>)f.Call("ContactMaterials",
                new List<ClientCard> { box, blue1, cannon, rabbit, blue2 }, 3, 3, false);
            return pick.Count == 3 && pick.Contains(blue1) && pick.Contains(blue2) && pick.Contains(rabbit);
        });
        Check("last Table takes third World at 3000 LP", () =>
        {
            var f = new Fixture(); f.Route(); f.Set("_worldSearches", 2);
            f.Duel.Fields[1].LifePoints = 3000;
            f.Card(C.Warlock, CardLocation.MonsterZone); f.Card(C.Cat, CardLocation.Grave);
            return f.Search(C.Table, C.World, C.Table, C.Blue, C.Terror) == C.World;
        });
        Check("180506 drawn Cannon does not disqualify a burn candidate", () =>
        {
            var f = new Fixture();
            foreach (int id in new[] { C.World, C.Bookmark, C.Rabbit, C.Cannon, C.Box })
                f.Card(id, CardLocation.Hand);
            return (bool)f.Call("Ftk");
        });
        Check("180506 control must keep Rabbit and Box instead of fusing", () =>
        {
            var f = new Fixture();
            f.Card(C.World, CardLocation.SpellZone, 5);
            f.Card(C.Blue, CardLocation.Hand);
            f.Card(C.Cannon, CardLocation.Hand);
            f.Card(C.Warlock, CardLocation.Grave); // true control-only state
            f.Card(C.Rabbit, CardLocation.MonsterZone, 0);
            f.Card(C.Cat, CardLocation.MonsterZone, 1);
            f.Card(C.Box, CardLocation.MonsterZone, 2);
            return !f.Handler("SummonUltimate", f.Card(C.Ultimate, CardLocation.Extra), -1, ExecutorType.SpSummon);
        });
        Check("180506 Main2 at 100 LP: Normal Summon Cannon", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.Phase = DuelPhase.Main2;
            f.Duel.Fields[1].LifePoints = 100;
            var cannon = f.Card(C.Cannon, CardLocation.Hand);
            return f.Handler("SummonCannonLethal", cannon, -1, ExecutorType.Summon);
        });
        Check("180506 alternative lethal: Cat summons drawn Cannon", () =>
        {
            var f = new Fixture(); f.Duel.Turn = 3; f.Duel.Phase = DuelPhase.Main2;
            f.Duel.Fields[1].LifePoints = 100;
            f.Card(C.World, CardLocation.SpellZone, 5);
            var cat = f.Card(C.Cat, CardLocation.MonsterZone);
            var cannon = f.Card(C.Cannon, CardLocation.Hand);
            var blue = f.Card(C.Blue, CardLocation.Hand);
            if (!f.Handler("CatCannonLethal", cat, C.Cat * 16 + 1)) return false;
            var choice = f.Bot.OnSelectCard(new List<ClientCard> { blue, cannon }, 1, 1, HintMsg.SpSummon, false);
            return choice != null && choice.Count == 1 && choice[0] == cannon;
        });
        Check("Cannon waits for lethal then can use four bodies", () =>
        {
            var f = new Fixture(); f.Route();
            var cannon = f.Card(C.Cannon, CardLocation.MonsterZone);
            f.Card(C.Warlock, CardLocation.MonsterZone, 1);
            f.Card(C.Ultimate, CardLocation.MonsterZone, 2);
            f.Card(C.Cat, CardLocation.MonsterZone, 3);
            f.Duel.Fields[1].LifePoints = 3000;
            if (f.Handler("CannonLethal", cannon, C.Cannon * 16)) return false;
            f.Duel.Fields[1].LifePoints = 2000;
            return f.Handler("CannonLethal", cannon, C.Cannon * 16);
        });
    }

    public static int Main(string[] args)
    {
        if (args.Length != 2) { Console.Error.WriteLine("Usage: ToonFtkChecks cards.cdb AI_Toon.ydk"); return 2; }
        NamedCardsManager.Init(Path.GetFullPath(args[0]));
        Initial = new List<NamedCard>();
        foreach (string raw in File.ReadAllLines(args[1]))
        {
            string line = raw.Trim();
            if (line == "#extra" || line == "!side") break;
            int id;
            if (int.TryParse(line, out id))
            {
                NamedCard card = NamedCard.Get(id);
                if (card == null) throw new InvalidOperationException("Missing deck card " + id);
                Initial.Add(card);
            }
        }
        Run();
        Console.WriteLine("Observed-state checks: " + (Checks - Failures) + "/" + Checks + "; NOT a native duel");
        return Failures == 0 ? 0 : 1;
    }
}
