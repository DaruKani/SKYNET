using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;

internal static class BE2025Checks
{
    private const int Spirit = 42097666, BlueEyes = 89631139, JetDragon = 30576089;
    private const int Tyrant = 11443677, TrueLight = 62089826, Impermanence = 10045474;
    private static readonly Dictionary<string, bool> Results = new Dictionary<string, bool>();

    private static ClientCard Card(int id, CardLocation location)
    {
        var card = new ClientCard(id, location, 0, (int)CardPosition.FaceUpAttack) { Controller = 0 };
        // In a duel these two properties come from MSG_UPDATE_DATA.
        typeof(ClientCard).GetProperty("Type").SetValue(card, card.Data.Type, null);
        typeof(ClientCard).GetProperty("Attack").SetValue(card, card.Data.Attack, null);
        return card;
    }

    private static void Check(string name, bool passed)
    {
        Results.Add(name, passed);
        Console.WriteLine((passed ? "PASS " : "FAIL ") + name);
    }

    private static GameAI CreateBot(Deck deck, out Duel duel)
    {
        duel = new Duel { Turn = 3, Player = 0, Phase = DuelPhase.Main1 };
        duel.Fields[0].Init(deck.Cards.Count, 0, 0);
        duel.Fields[0].SetInitialDeck(deck.Cards);
        duel.Fields[1].Init(40, 0, 1);
        var ai = new GameAI(new GameClient(new WindBotInfo { Deck = "BE2025", Dialog = "default", Chat = false }), duel);
        ai.Executor = DecksManager.Instantiate(ai, duel);
        return ai;
    }

    private static ClientCard Choose(GameAI ai, int hint, params ClientCard[] offered)
    {
        return ai.OnSelectCard(offered, 1, 1, hint, false).Single();
    }

    private static void SpiritChecks(Deck deck)
    {
        Duel duel;
        GameAI ai = CreateBot(deck, out duel);
        ClientField bot = duel.Fields[0];
        ClientCard spirit = Card(Spirit, CardLocation.MonsterZone);
        bot.MonsterZone[0] = spirit;
        for (int slot = 1; slot < 5; slot++)
            bot.MonsterZone[slot] = Card(14558127, CardLocation.MonsterZone);
        int summon = ai.Executor.Util.GetStringId(Spirit, 2);
        Check("Spirit accepts its on-Link Summon Mausoleum search", ai.OnSelectEffectYn(spirit, ai.Executor.Util.GetStringId(Spirit, 0)));
        Check("Spirit holds with no Blue-Eyes monster in hand or graveyard", !ai.OnSelectEffectYn(spirit, summon));

        ClientCard jetHand = Card(JetDragon, CardLocation.Hand);
        ClientCard jetGrave = Card(JetDragon, CardLocation.Grave);
        bot.Hand.Add(jetHand);
        Check("Spirit accepts a Jet Dragon with all five main zones occupied", ai.OnSelectEffectYn(spirit, summon));
        bot.Graveyard.Add(jetGrave);
        duel.CurrentChain.Add(spirit);
        duel.CurrentChainInfo.Add(new ChainInfo(spirit, 0, summon));
        duel.SolvingChainIndex = 1;
        Check("Spirit keeps Jet Dragon's effects and attack by summoning from hand",
            Choose(ai, HintMsg.SpSummon, jetGrave, jetHand) == jetHand);

        ClientCard hand = Card(BlueEyes, CardLocation.Hand);
        ClientCard grave = Card(BlueEyes, CardLocation.Grave);
        bot.Hand.Add(hand);
        bot.Graveyard.Add(grave);
        Check("Spirit saves the hand copy when graveyard Blue-Eyes is offered",
            Choose(ai, HintMsg.SpSummon, hand, grave) == grave);
        Check("Spirit accepts the remaining hand copy when the graveyard copy is unavailable",
            Choose(ai, HintMsg.SpSummon, hand) == hand);
    }

    private static void TyrantChecks(Deck deck)
    {
        Duel duel;
        GameAI ai = CreateBot(deck, out duel);
        ClientField bot = duel.Fields[0];
        ClientCard tyrant = Card(Tyrant, CardLocation.MonsterZone);
        ClientCard light = Card(TrueLight, CardLocation.Grave);
        ClientCard interruption = Card(Impermanence, CardLocation.Grave);
        bot.MonsterZone[0] = tyrant;
        bot.Graveyard.Add(light);
        bot.Graveyard.Add(interruption);
        duel.CurrentChain.Add(tyrant);
        duel.CurrentChainInfo.Add(new ChainInfo(tyrant));
        Check("Tyrant accepts the trap-setting trigger with an open zone", ai.OnSelectEffectYn(tyrant, -1));
        Check("Tyrant selects an offered True Light", Choose(ai, HintMsg.Set, interruption, light) == light);
        bot.SpellZone[0] = Card(TrueLight, CardLocation.SpellZone);
        Check("Tyrant prioritizes interruption over a redundant True Light",
            Choose(ai, HintMsg.Set, light, interruption) == interruption);
        Check("Tyrant uses the only offered settable trap", Choose(ai, HintMsg.Set, interruption) == interruption);
        for (int slot = 1; slot < 5; slot++)
            bot.SpellZone[slot] = Card(Impermanence, CardLocation.SpellZone);
        Check("Tyrant holds when every spell and trap zone is occupied", !ai.OnSelectEffectYn(tyrant, -1));
    }

    private static void GuideChecks(Deck deck)
    {
        const int crimson = 63436931, ultimate = 89604813, sifr = 26268488, blazar = 21123811;
        const int rumble = 88901994, wishes = 80326401, roar = 17725109, sage = 8240199;
        Duel duel;
        GameAI ai = CreateBot(deck, out duel);
        ClientField bot = duel.Fields[0];
        ClientCard dragon = Card(crimson, CardLocation.MonsterZone);
        ClientCard partner = Card(ultimate, CardLocation.MonsterZone);
        foreach (ClientCard synchro in new[] { dragon, partner })
            typeof(ClientCard).GetProperty("Level").SetValue(synchro, 12, null);
        bot.MonsterZone[0] = dragon;
        var protect = Card(sifr, CardLocation.Extra);
        var negate = Card(blazar, CardLocation.Extra);
        bot.ExtraDeck.Add(protect);
        bot.ExtraDeck.Add(negate);
        int convert = ai.Executor.Util.GetStringId(crimson, 1);
        Check("Crimson cannot use itself as the only Level 12", !ai.OnSelectEffectYn(dragon, convert));
        Check("Rejected tag leaves no target", !ai.HaveSelectedCards());
        Check("Rumble search needs no second Synchro",
            ai.OnSelectEffectYn(dragon, ai.Executor.Util.GetStringId(crimson, 0)));
        duel.CurrentChain.Add(dragon);
        duel.CurrentChainInfo.Add(new ChainInfo(dragon));
        duel.SolvingChainIndex = 1;
        Check("Crimson searches Rumble", Choose(ai, HintMsg.AddToHand, Card(wishes, CardLocation.Deck),
            Card(rumble, CardLocation.Deck)).Id == rumble);
        duel.SolvingChainIndex = 0;
        bot.MonsterZone[1] = partner;
        Check("A second Level 12 enables the tag", ai.OnSelectEffectYn(dragon, convert));
        Check("Select the offered partner", Choose(ai, HintMsg.Faceup, dragon, partner) == partner);
        duel.SolvingChainIndex = 1;
        Check("First tag protects the board", Choose(ai, HintMsg.SpSummon, negate, protect) == protect);
        bot.MonsterZone[2] = Card(sifr, CardLocation.MonsterZone);
        Check("Later tag chooses Blazar", Choose(ai, HintMsg.SpSummon, protect, negate) == negate);
        bot.MonsterZone[1] = null;
        ai.OnChainEnd();
        Check("Removed Level 12 ends the opening", !ai.OnSelectEffectYn(dragon, convert));

        ai = CreateBot(deck, out duel);
        var stardust = Card(sifr, CardLocation.MonsterZone);
        duel.Fields[0].MonsterZone[0] = stardust;
        int disable = ai.Executor.Util.GetStringId(sifr, 0);
        Check("Sifr declines without an opposing chain", !ai.OnSelectEffectYn(stardust, disable));
        var handTrap = Card(14558127, CardLocation.Hand);
        handTrap.Controller = 1;
        duel.CurrentChain.Add(handTrap);
        duel.CurrentChainInfo.Add(new ChainInfo(handTrap, 1, -1));
        duel.LastChainPlayer = 1;
        Check("Negate a hand effect with no opposing field and no queued destruction",
            ai.OnSelectEffectYn(stardust, disable) && !ai.HaveSelectedCards());
        duel.CurrentChain.Add(stardust);
        duel.CurrentChainInfo.Add(new ChainInfo(stardust, 0, disable));
        duel.SolvingChainIndex = 2;
        var backrow = new ClientCard(0, CardLocation.SpellZone, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
        Check("Destroy offered opposing backrow without inspecting its identity",
            Choose(ai, HintMsg.Destroy, stardust, backrow) == backrow);
        Check("Protect the partner if the opponent left no card",
            Choose(ai, HintMsg.Destroy, partner, stardust) == stardust);

        ai = CreateBot(deck, out duel);
        bot = duel.Fields[0];
        var spell = Card(wishes, CardLocation.Hand);
        var discard = Card(BlueEyes, CardLocation.Hand);
        bot.Hand.Add(spell);
        bot.Hand.Add(discard);
        int search = ai.Executor.Util.GetStringId(wishes, 0);
        bot.SetInitialDeck(new[] { NamedCard.Get(roar) });
        Check("Wishes rejects the missing tuner before discarding",
            !ai.OnSelectEffectYn(spell, search) && !ai.HaveSelectedCards());
        bot.SetInitialDeck(deck.Cards);
        Check("Both searches live", ai.OnSelectEffectYn(spell, search));
        Check("Pay only the discard", Choose(ai, HintMsg.Discard, discard) == discard && !ai.HaveSelectedCards());
        duel.CurrentChain.Add(spell);
        duel.CurrentChainInfo.Add(new ChainInfo(spell));
        duel.SolvingChainIndex = 1;
        Check("Wishes spell priority", Choose(ai, HintMsg.AddToHand, Card(43219114, CardLocation.Deck),
            Card(roar, CardLocation.Deck)).Id == roar);
        Check("Wishes tuner priority", Choose(ai, HintMsg.AddToHand, Card(97268402, CardLocation.Deck),
            Card(sage, CardLocation.Deck)).Id == sage);
        ai.OnChainEnd();
        Check("No search queue survives interruption", !ai.HaveSelectedCards());
    }

    private static void RoarChecks(Deck deck)
    {
        const int mausoleum = 24382602, maiden = 17947697, wishes = 80326401;
        const int roar = 17725109, neo = 56532353, fusion = 71143015;
        Duel duel;
        GameAI ai = CreateBot(deck, out duel);
        ClientField bot = duel.Fields[0];
        var spell = Card(roar, CardLocation.Hand);
        var field = Card(mausoleum, CardLocation.SpellZone);
        var dragon = Card(BlueEyes, CardLocation.Deck);
        var link = Card(Spirit, CardLocation.MonsterZone);
        var equip = Card(neo, CardLocation.Extra);
        var tyrant = Card(Tyrant, CardLocation.Extra);
        bot.Hand.Add(spell);
        bot.SpellZone[5] = field;
        bot.SpellZone[0] = Card(TrueLight, CardLocation.SpellZone);
        bot.MonsterZone[5] = link;
        bot.Graveyard.Add(Card(maiden, CardLocation.Grave));
        bot.Graveyard.Add(Card(wishes, CardLocation.Grave));
        bot.ExtraDeck.Add(tyrant);
        bot.ExtraDeck.Add(equip);
        int desc = ai.Executor.Util.GetStringId(roar, 0);
        Check("Roar can preserve Mausoleum while Spirit holds Maiden in the GY", ai.OnSelectEffectYn(spell, desc));
        Check("Select the offered normal Dragon", Choose(ai, HintMsg.SpSummon, dragon) == dragon);
        bot.ExtraDeck.Remove(tyrant);
        Check("Missing Tyrant preserves Roar", !ai.OnSelectEffectYn(spell, desc));
        bot.ExtraDeck.Add(tyrant);
        bot.ExtraDeck.Remove(equip);
        Check("No equip leaves the original revival available", !ai.OnSelectEffectYn(spell, desc));
        bot.ExtraDeck.Add(equip);
        var ultimate = Card(fusion, CardLocation.Hand);
        bot.Hand.Add(ultimate);
        Check("Keep the Ultimate Fusion line intact", !ai.OnSelectEffectYn(spell, desc));
        bot.Hand.Remove(ultimate);
        bot.SpellZone[0] = null;
        Check("No True Light means no early Roar", !ai.OnSelectEffectYn(spell, desc));
        bot.SpellZone[0] = Card(TrueLight, CardLocation.SpellZone);
        bot.Graveyard.Add(Card(BlueEyes, CardLocation.Grave));
        Check("Do not spend Roar if Spirit already has a revival", !ai.OnSelectEffectYn(spell, desc));
        bot.Graveyard.RemoveAt(2);
        bot.SpellZone[5] = null;
        Check("Interrupted Link search skips the extension", !ai.OnSelectEffectYn(spell, desc));
        bot.SpellZone[5] = field;
        Check("No stale target survives rejected offers", !ai.HaveSelectedCards());
        bot.Hand.Remove(spell);
        bot.Graveyard.Add(Card(roar, CardLocation.Grave));
        Check("When Roar loses its summon, use Mausoleum on the Link",
            ai.OnSelectEffectYn(field, ai.Executor.Util.GetStringId(mausoleum, 0))
            && Choose(ai, HintMsg.Faceup, link) == link);

        ai = CreateBot(deck, out duel);
        duel.IsNewRule = true;
        duel.IsNewRule2020 = true;
        bot = duel.Fields[0];
        ClientCard tuner = Card(maiden, CardLocation.MonsterZone);
        ClientCard body = Card(BlueEyes, CardLocation.MonsterZone);
        ClientCard boss = Card(Tyrant, CardLocation.MonsterZone);
        ClientCard[] monsters = { boss, tuner, body };
        for (int i = 0; i < monsters.Length; ++i)
        {
            bot.MonsterZone[i] = monsters[i];
            monsters[i].Sequence = i;
            typeof(ClientCard).GetProperty("Level").SetValue(monsters[i], monsters[i].Data.Level, null);
        }
        duel.MainPhase = new MainPhase { CanEndPhase = true };
        duel.MainPhase.SpecialSummonableCards.Add(Card(59822133, CardLocation.Extra));
        Check("A Spirit Synchro is offered with two Level 8 options",
            ai.OnSelectIdleCmd(duel.MainPhase).Action == MainPhaseAction.MainAction.SpSummon);
        IList<ClientCard> material = ai.OnSelectCard(monsters, 2, 2, HintMsg.SynchroMaterial, false);
        Check("Spend Blue-Eyes and Maiden before Tyrant",
            material.Count == 2 && material.Contains(tuner) && material.Contains(body));
        ai.CleanSelectMaterials();
    }

    private static void PrimiteChecks(Deck deck)
    {
        const int beryl = 63198739, lode = 56506740, beam = 29095457;
        const int sage = 8240199, wishes = 80326401, mausoleum = 24382602, roar = 17725109;
        Duel duel;
        GameAI ai = CreateBot(deck, out duel);
        var bot = duel.Fields[0];
        var enemy = duel.Fields[1];
        var package = deck.SideCards.Where(c => Card(c.Id, CardLocation.Hand).IsCode(beryl, lode, beam)).ToList();
        Check("Primite package stays in Side", package.Count == 7 && !bot.HasInDeck(lode) && !bot.HasInDeck(beam));
        var lodeCard = Card(lode, CardLocation.Hand);
        Check("Missing targets reject Lode", !ai.OnSelectEffectYn(lodeCard, -1) && !ai.HaveSelectedCards());
        bot.SetInitialDeck(deck.Cards.Skip(package.Count).Concat(package));
        var berylCard = Card(beryl, CardLocation.Hand);
        var tutor = Card(sage, CardLocation.Hand);
        var drill = Card(beam, CardLocation.Deck);
        var search = Card(lode, CardLocation.Deck);
        bot.Hand.Add(berylCard);
        bot.Hand.Add(tutor);
        Func<ClientCard, ExecutorType, int, bool> offer = (c, action, desc) =>
        {
            ai.Executor.SetCard(action, c, desc);
            return ai.Executor.Executors.Any(e => e.CardId == c.Id && e.Type == action && (e.Func == null || e.Func()));
        };
        Action<ClientCard, bool> link = (c, solving) =>
        {
            duel.CurrentChain.Add(c);
            duel.CurrentChainInfo.Add(new ChainInfo(c, c.Controller, -1));
            duel.SolvingChainIndex = solving ? duel.CurrentChain.Count : 0;
            duel.LastChainPlayer = c.Controller;
        };
        Action clear = () =>
        {
            duel.CurrentChain.Clear();
            duel.CurrentChainInfo.Clear();
            duel.SolvingChainIndex = 0;
            duel.LastChainPlayer = -1;
            ai.OnChainEnd();
        };
        Check("Normal Beryl first", offer(berylCard, ExecutorType.Summon, -1));
        bot.Hand.Remove(berylCard);
        berylCard.Location = CardLocation.MonsterZone;
        bot.MonsterZone[0] = berylCard;
        Check("Beryl offers a set", ai.OnSelectEffectYn(berylCard, ai.Executor.Util.GetStringId(beryl, 0)));
        link(berylCard, true);
        Check("Set Lode over Drillbeam", Choose(ai, HintMsg.Set, drill, search) == search);
        clear();
        lodeCard.Location = CardLocation.SpellZone;
        lodeCard.Position = (int)CardPosition.FaceDownDefence;
        bot.SpellZone[0] = lodeCard;
        Check("Lode from set", ai.OnSelectEffectYn(lodeCard, -1));
        lodeCard.Position = (int)CardPosition.FaceUpAttack;
        link(lodeCard, true);
        Check("Beryl into Lode into Drillbeam",
            Choose(ai, HintMsg.AddToHand, Card(beryl, CardLocation.Deck), drill) == drill);
        clear();
        drill.Location = CardLocation.Hand;
        bot.Hand.Add(drill);
        var access = Card(wishes, CardLocation.Hand);
        bot.Hand.Add(access);
        Check("Wishes while Beryl is present", ai.OnSelectEffectYn(access, ai.Executor.Util.GetStringId(wishes, 0)));
        Check("Discard recoverable Drillbeam", Choose(ai, HintMsg.Discard, tutor, drill) == drill);
        bot.Hand.Remove(drill);
        drill.Location = CardLocation.Grave;
        bot.Graveyard.Add(drill);
        link(access, true);
        Check("Primite Wishes finds Roar", Choose(ai, HintMsg.AddToHand,
            Card(71143015, CardLocation.Deck), Card(roar, CardLocation.Deck)).Id == roar);
        clear();
        Check("Set the discarded Drillbeam", ai.OnSelectEffectYn(drill, ai.Executor.Util.GetStringId(beam, 1)));
        var spirit = Card(Spirit, CardLocation.Extra);
        duel.MainPhase.SpecialSummonableCards.Add(spirit);
        Check("Do not tribute Beryl before linking", !ai.OnSelectEffectYn(berylCard, ai.Executor.Util.GetStringId(beryl, 1)));
        Check("Link Beryl into Spirit", offer(spirit, ExecutorType.SpSummon, -1) &&
            Choose(ai, HintMsg.LinkMaterial, tutor, berylCard) == berylCard);
        bot.MonsterZone[0] = null;
        berylCard.Location = CardLocation.Grave;
        bot.Graveyard.Add(berylCard);
        Check("No reset without Primite monster", !ai.OnSelectEffectYn(drill, ai.Executor.Util.GetStringId(beam, 1)));
        spirit.Location = CardLocation.MonsterZone;
        bot.MonsterZone[5] = spirit;
        bot.SpellZone[5] = Card(mausoleum, CardLocation.SpellZone);
        Check("Mausoleum enables Sage while Spirit is present", offer(tutor, ExecutorType.Summon, -1));
        bot.MonsterZone[5] = null;
        bot.SetInitialDeck(deck.Cards);
        Check("Lode can still summon when no search remains", ai.OnSelectEffectYn(lodeCard, -1));
        link(lodeCard, false);
        Check("Declare Blue-Eyes from the offer", ai.OnAnnounceCard(new[] { sage, BlueEyes }) == BlueEyes);
        Check("Never announce outside the offer", ai.OnAnnounceCard(new[] { sage }) == sage);
        duel.SolvingChainIndex = 1;
        Check("Summon from Deck before using hand or GY",
            Choose(ai, HintMsg.SpSummon, Card(BlueEyes, CardLocation.Hand), Card(BlueEyes, CardLocation.Grave),
                Card(BlueEyes, CardLocation.Deck)).Location == CardLocation.Deck);
        clear();
        var normal = Card(BlueEyes, CardLocation.MonsterZone);
        bot.MonsterZone[0] = normal;
        bot.Graveyard.Remove(drill);
        drill.Location = CardLocation.SpellZone;
        bot.SpellZone[1] = drill;
        duel.Player = 1;
        duel.Phase = DuelPhase.Main1;
        Check("Decline Drillbeam on an empty field", !ai.OnSelectEffectYn(drill, -1));
        var target = Card(sage, CardLocation.MonsterZone);
        target.Controller = 1;
        enemy.MonsterZone[0] = target;
        var larger = Card(JetDragon, CardLocation.MonsterZone);
        larger.Controller = 1;
        enemy.MonsterZone[1] = larger;
        link(target, false);
        Check("Answer a face-up activation", ai.OnSelectEffectYn(drill, -1));
        link(drill, false);
        Check("Avoid an unnecessary reveal", !ai.Executor.OnSelectYesNo(ai.Executor.Util.GetStringId(beam, 0)));
        Check("Target the responding card over a larger monster",
            Choose(ai, HintMsg.Faceup, normal, larger, target) == target);
        clear();
        bot.MonsterZone[0] = null;
        link(target, false);
        Check("No field or reveal cost", !ai.OnSelectEffectYn(drill, -1) && !ai.HaveSelectedCards());
        var reveal = Card(BlueEyes, CardLocation.Hand);
        bot.Hand.Add(reveal);
        Check("Reveal available", ai.OnSelectEffectYn(drill, -1));
        link(drill, false);
        Check("Reveal from offered hand", Choose(ai, HintMsg.Confirm, tutor, reveal) == reveal);
        clear();
        duel.Player = 0;
        duel.Phase = DuelPhase.Standby;
        bot.MonsterZone[0] = normal;
        Check("Beryl recovers next Standby", ai.OnSelectEffectYn(berylCard, ai.Executor.Util.GetStringId(beryl, 2)));
    }

    private static int Main(string[] args)
    {
        if (args.Length != 3) return 2;
        string error = null;
        try
        {
            Config.Load(new string[0]);
            NamedCardsManager.Init(args[0]);
            DecksManager.Init();
            Deck deck = Deck.Load(args[1]);
            if (!DecksManager.HasDeck("BE2025") || deck == null || !deck.ExtraCards.Any(c => Card(c.Id, CardLocation.Extra).IsCode(Tyrant)) ||
                !deck.ExtraCards.Any(c => Card(c.Id, CardLocation.Extra).IsCode(Spirit)))
                throw new InvalidDataException("Supply the registered BE2025 deck with Spirit and Tyrant in the Extra Deck.");
            SpiritChecks(deck);
            TyrantChecks(deck);
            GuideChecks(deck);
            RoarChecks(deck);
            PrimiteChecks(deck);
        }
        catch (Exception exception)
        {
            error = exception.ToString();
            Console.Error.WriteLine(error);
        }
        bool passed = error == null && Results.Values.All(result => result);
        File.WriteAllText(args[2], new JavaScriptSerializer().Serialize(new
        {
            format = "windbot-be-2025-check-v1", passed, results = Results, error
        }));
        Console.WriteLine("{0} {1} BE2025 focused checks.", passed ? "PASS" : "FAIL", Results.Count);
        return passed ? 0 : 1;
    }
}
