using System;
using System.Linq;
using System.Reflection;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

// Focused checks on compiled executor offers. Native opening tests run separately.
internal static class ExosisterChecks
{
    private const int Zeus = 90448279, Mikailis = 42741437, Kaspitell = 78135071;
    private const int Magnifica = 59242457, Returnia = 197042, Martha = 37343995;
    private const int Stella = 43863925, BlueEyes = 89631139;
    private static int passed;

    private static void Check(bool success, string detail)
    {
        if (!success) throw new InvalidOperationException(detail);
        passed++;
    }

    private static ClientCard Card(int id, CardLocation location, int controller = 0)
    {
        var card = new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = controller };
        foreach (string field in new[] { "Type", "Level", "Attack", "Defense", "Attribute", "Race" })
            typeof(ClientCard).GetProperty(field).SetValue(card, card.Data.GetType().GetProperty(field).GetValue(card.Data));
        return card;
    }

    private sealed class Fixture
    {
        internal readonly Duel Duel = new Duel();
        internal readonly GameAI AI;
        internal readonly ClientCard Source, Boss = Card(Zeus, CardLocation.Extra);
        internal ClientField Bot { get { return Duel.Fields[0]; } }
        internal ClientField Enemy { get { return Duel.Fields[1]; } }

        internal Fixture(int source = Mikailis)
        {
            Bot.Init(40, 0, 0);
            Enemy.Init(40, 0, 1);
            Bot.LifePoints = Enemy.LifePoints = 8000;
            Bot.SetInitialDeck(new[] { Martha, Martha, Stella }.Select(NamedCard.Get));
            Duel.Turn = 3;
            Duel.Player = 0;
            Duel.Phase = DuelPhase.Main2;
            AI = new GameAI(new GameClient(new WindBotInfo { Chat = false, Deck = "Exosister", Dialog = "default" }), Duel);
            Type type = typeof(Executor).Assembly.GetType("WindBot.Game.AI.Decks.ExosisterExecutor", true);
            AI.Executor = (Executor)Activator.CreateInstance(type, AI, Duel);
            AI.OnNewTurn();
            AI.OnNewPhase();
            Bot.ExtraDeck.Add(Boss);
            Source = Bot.MonsterZone[0] = Card(source, CardLocation.MonsterZone);
            Source.RawOverlays.Add(Martha);
            Enemy.MonsterZone[0] = Card(BlueEyes, CardLocation.MonsterZone, 1);
        }

        internal bool Summon(bool offer = true)
        {
            var main = new MainPhase { CanEndPhase = true };
            if (offer) main.SpecialSummonableCards.Add(Boss);
            Duel.MainPhase = main;
            return AI.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.SpSummon;
        }

        internal bool Activate(int offset)
        {
            return AI.OnSelectEffectYn(Source, offset < 0 ? -1 : Zeus * 16 + offset);
        }
    }

    public static void Main(string[] args)
    {
        WindBot.Config.Load(new string[0]);
        NamedCardsManager.Init(args[0]);
        var f = new Fixture();
        Check(!f.Summon(false), "Cannot assume an Xyz battled");
        f.Duel.Phase = DuelPhase.Main1;
        Check(!f.Summon(), "Overlay before battle");
        f.Duel.Phase = DuelPhase.Main2;
        f.Source.RawOverlays.Clear();
        Check(!f.Summon(), "No material for a reset");
        f.Source.RawOverlays.Add(Stella);
        Check(f.Summon(), "Missed post-battle recovery");
        var spent = Card(Kaspitell, CardLocation.MonsterZone);
        var choice = f.AI.OnSelectCard(new[] { spent, f.Source }, 1, 1, HintMsg.XyzMaterial, false);
        Check(choice.Count == 1 && choice[0] == f.Source, "Selected the wrong Xyz");
        Check(!new Fixture(Magnifica).Summon(), "Converted a live Magnifica");
        var protect = new Fixture();
        protect.Bot.SpellZone[0] = Card(Returnia, CardLocation.SpellZone);
        protect.Enemy.MonsterZone[1] = Card(BlueEyes, CardLocation.MonsterZone, 1);
        Check(!protect.Summon(), "Turned off Returnia");
        var weak = new Fixture();
        weak.Enemy.MonsterZone[0] = Card(Stella, CardLocation.MonsterZone, 1);
        Check(!weak.Summon(), "Converted for a lone small monster");

        var effect = new Fixture(Zeus);
        Check(!effect.Activate(1), "Reset without two overlays");
        effect.Source.RawOverlays.Add(Mikailis);
        Check(!effect.Activate(-1), "Unknown description authorized a reset");
        Check(effect.Activate(1), "Declined a profitable reset");
        effect.Bot.SpellZone[0] = Card(Returnia, CardLocation.SpellZone);
        Check(!effect.Activate(1), "Spent backrow for an even trade");
        effect.Enemy.MonsterZone[0] = null;
        Check(!effect.Activate(1), "Cleared our own field");
        Check(effect.Activate(2), "Missed independent attachment trigger");
        effect.Duel.CurrentChain.Add(effect.Source);
        effect.Duel.CurrentChainInfo.Add(new ChainInfo(effect.Source, 0, Zeus * 16 + 2));
        effect.Duel.SolvingChainIndex = 1;
        var spare = Card(Martha, CardLocation.Deck);
        var hand = Card(Stella, CardLocation.Hand);
        var extra = Card(Magnifica, CardLocation.Extra);
        effect.Bot.ExtraDeck.Add(extra);
        var selected = effect.AI.OnSelectCard(new[] { extra, hand, spare }, 1, 1, HintMsg.XyzMaterial, false);
        Check(selected.Count == 1 && selected[0] == spare, "Attachment consumed a unique resource");
        Console.WriteLine("PASS " + passed + " Exosister checks.");
    }
}
