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

internal static class BlueEyes_2025Checks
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
        var ai = new GameAI(new GameClient(new WindBotInfo { Deck = "Blue-Eyes_2025", Dialog = "default", Chat = false }), duel);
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

    private static GameAI PlanningBot(Deck deck, out Duel duel, params int[] hand)
    {
        GameAI ai = CreateBot(deck, out duel);
        duel.Turn = 1;
        duel.Fields[0].LifePoints = duel.Fields[1].LifePoints = 8000;
        var bot = duel.Fields[0];
        foreach (var card in deck.ExtraCards)
            bot.ExtraDeck.Add(Card(card.Id, CardLocation.Extra));
        ai.OnNewTurn();
        ai.OnNewPhase();
        var remaining = deck.Cards.ToList();
        foreach (int id in hand)
        {
            ClientCard card = Card(id, CardLocation.Hand);
            typeof(ClientCard).GetProperty("Level").SetValue(card, card.Data.Level, null);
            remaining.Remove(remaining.First(c => c.Id == id));
            card.Sequence = bot.Hand.Count;
            bot.Hand.Add(card);
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
        }
        bot.SetInitialDeck(remaining);
        return ai;
    }

    private static void AddLink(GameAI ai, Duel duel, ClientCard card, int desc)
    {
        ai.OnChaining(card, card.Controller);
        duel.CurrentChain.Add(card);
        duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, desc));
        duel.LastChainPlayer = card.Controller;
        duel.LastChainLocation = card.Location;
    }

    private static void NormalSummoned(GameAI ai, Duel duel, ClientCard sage)
    {
        ClientField bot = duel.Fields[0];
        duel.LastSummonPlayer = 0;
        ai.OnSummoning();
        bot.Hand.Remove(sage);
        sage.Location = CardLocation.MonsterZone;
        bot.MonsterZone[0] = sage;
        ai.OnMove(sage, 0, (int)CardLocation.Hand, 0, (int)CardLocation.MonsterZone);
    }

    private static void InterruptedSpirit(Deck deck)
    {
        const int maiden = 17947697, wishes = 80326401, roar = 17725109, sage = 8240199;
        foreach (bool spent in new[] { false, true })
        {
            Duel duel;
            GameAI ai = PlanningBot(deck, out duel, maiden, wishes, 97268402, 97268402, 94145021);
            var bot = duel.Fields[0];
            foreach (var card in bot.Hand.Take(2).ToList())
            {
                bot.Hand.Remove(card);
                card.Location = CardLocation.Grave;
                bot.Graveyard.Add(card);
            }
            bot.Graveyard.Add(Card(sage, CardLocation.Grave));
            var light = bot.SpellZone[1] = Card(TrueLight, CardLocation.SpellZone);
            var link = bot.ExtraDeck.First(c => c.Id == Spirit);
            bot.ExtraDeck.Remove(link);
            link.Sequence = 5;
            link.Location = CardLocation.MonsterZone;
            bot.MonsterZone[5] = link;
            AddLink(ai, duel, link, Spirit * 16);
            duel.SolvingChainIndex = 1;
            duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(1);
            ai.OnChainEnd();
            duel.CurrentChain.Clear();
            duel.CurrentChainInfo.Clear();
            duel.NegatedChainIndexList.Clear();
            duel.SolvingChainIndex = 0;
            duel.LastChainPlayer = -1;
            typeof(ClientCard).GetProperty("Disabled").SetValue(link, 1, null);
            if (spent)
                bot.Graveyard.Add(Card(roar, CardLocation.Grave));
            var main = IdleOffer(duel, null, light);
            main.ActivableDescs[0] = TrueLight * 16;
            var result = ai.OnSelectIdleCmd(main);
            if (spent)
            {
                Check("True Light cannot set a Roar already in the GY",
                    result.Action != MainPhaseAction.MainAction.Activate && !ai.HaveSelectedCards());
                continue;
            }
            Check("True Light rescues the interrupted Link search without a Blue-Eyes in hand or GY",
                result.Action == MainPhaseAction.MainAction.Activate && Private(ai, "_prediction") != null);
            AddLink(ai, duel, light, TrueLight * 16);
            duel.SolvingChainIndex = 1;
            ClientCard offeredRoar = Card(roar, CardLocation.Deck);
            Check("Resolve the exact offered Roar ahead of competing sets", Choose(ai, HintMsg.Set,
                Card(43219114, CardLocation.Deck), offeredRoar) == offeredRoar);
            offeredRoar.Location = CardLocation.SpellZone;
            bot.SpellZone[2] = offeredRoar;
            ai.OnChainSolved(1);
            ai.OnChainEnd();
            duel.CurrentChain.Clear();
            duel.CurrentChainInfo.Clear();
            duel.SolvingChainIndex = 0;
            duel.LastChainPlayer = -1;
            var spirit = bot.ExtraDeck.First(c => c.Id == 59822133);
            bot.ExtraDeck.Remove(spirit);
            bot.MonsterZone[0] = spirit;
            spirit.Location = CardLocation.MonsterZone;
            int tag = spirit.Id * 16 + 1;
            Check("Keep the lone recovered Spirit through the unprotected End Phase",
                ai.OnSelectChain(new[] { spirit }, new[] { tag }, new[] { false }) == -1);
            duel.Turn = 2;
            duel.Player = 1;
            duel.Phase = DuelPhase.Standby;
            ai.OnNewTurn();
            ai.OnNewPhase();
            var fallen = Card(BlueEyes, CardLocation.Grave);
            bot.Graveyard.Add(fallen);
            Check("A fresh True Light can restore Blue-Eyes before the opposing battle",
                ai.OnSelectChain(new[] { light }, new[] { TrueLight * 16 }, new[] { false }) == 0);
            Check("Revive from the offered graveyard", Choose(ai, HintMsg.SpSummon, fallen) == fallen);
            AddLink(ai, duel, light, TrueLight * 16);
            duel.SolvingChainIndex = 1;
            ai.OnChainSolved(1);
            ai.OnChainEnd();
            duel.CurrentChain.Clear();
            duel.CurrentChainInfo.Clear();
            duel.SolvingChainIndex = 0;
            duel.LastChainPlayer = -1;
            Check("Do not reuse True Light before the next turn",
                ai.OnSelectChain(new[] { light }, new[] { TrueLight * 16 }, new[] { false }) == -1);
            Check("Tag the recovered Spirit at the next opposing Standby",
                ai.OnSelectChain(new[] { spirit }, new[] { tag }, new[] { false }) == 0);
            Check("Use the offered Ultimate Spirit for live opposing-turn interaction",
                Choose(ai, HintMsg.SpSummon, Card(63436931, CardLocation.Extra),
                    Card(89604813, CardLocation.Extra)).Id == 89604813);
        }
    }

    private static void CrossoutChecks(Deck deck)
    {
        const int sageId = 8240199, maidenId = 17947697, crossout = 65681983, ash = 14558127, veiler = 97268402;
        foreach (int interruption in new[] { ash, veiler, Impermanence })
        {
            Duel duel;
            GameAI ai = PlanningBot(deck, out duel, sageId, crossout, 42141493, ash, Impermanence);
            ClientField bot = duel.Fields[0];
            ClientCard sage = bot.Hand[0], protect = bot.Hand[1];
            string label = "Crossout vs " + interruption + " ";
            duel.MainPhase = new MainPhase { CanEndPhase = true };
            duel.MainPhase.SummonableCards.Add(sage);
            Check(label + "normal Sage", ai.OnSelectIdleCmd(duel.MainPhase).Action == MainPhaseAction.MainAction.Summon);
            NormalSummoned(ai, duel, sage);
            Check(label + "trigger Sage", ai.OnSelectEffectYn(sage, sage.Id * 16));
            AddLink(ai, duel, sage, sage.Id * 16);
            ClientCard reply = Card(interruption, interruption == Impermanence ? CardLocation.SpellZone : CardLocation.Hand);
            reply.Controller = 1;
            AddLink(ai, duel, reply, -1);
            if (interruption != ash)
                duel.ChainTargets.Add(sage);
            Check(label + "protect Sage", ai.OnSelectEffectYn(protect, 0));
            bot.Hand.Remove(protect);
            protect.Location = CardLocation.SpellZone;
            bot.SpellZone[0] = protect;
            AddLink(ai, duel, protect, 0);
            Check(label + "declare only the public responding identity",
                ai.OnAnnounceCard(new[] { sageId, interruption, maidenId }) == interruption);
            duel.SolvingChainIndex = 3;
            ClientCard cost = Card(interruption, CardLocation.Deck);
            Check(label + "banish the actual offered copy", Choose(ai, HintMsg.Remove, cost) == cost);
            cost.Location = CardLocation.Removed;
            bot.Banished.Add(cost);
            ai.OnMove(cost, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Removed);
            ai.OnChainSolved(3);
            duel.SolvingChainIndex = 2;
            duel.NegatedChainIndexList.Add(2);
            ai.OnChainSolved(2);
            duel.SolvingChainIndex = 1;
            ClientCard maiden = Card(maidenId, CardLocation.Deck);
            Check(label + "Sage still adds Maiden after the intervening banish",
                Choose(ai, HintMsg.AddToHand, Card(veiler, CardLocation.Deck), maiden,
                    Card(67768675, CardLocation.Deck)) == maiden);
            ai.OnChainSolved(1);
            ai.OnChainEnd();
        }
    }

    private static MainPhase IdleOffer(Duel duel, ClientCard normal, params ClientCard[] spells)
    {
        var main = duel.MainPhase = new MainPhase { CanEndPhase = true };
        if (normal != null)
            main.SummonableCards.Add(normal);
        foreach (ClientCard spell in spells)
        {
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(spell);
            int desc = spell.IsCode(80326401, 17947697, 17725109) ? spell.Id * 16 : 0;
            if (spell.Location == CardLocation.Grave)
                ++desc;
            main.ActivableDescs.Add(desc);
        }
        return main;
    }

    private static object Private(GameAI ai, string name)
    {
        return ai.Executor.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance).GetValue(ai.Executor);
    }

    private static void Negated(Duel duel, GameAI ai, int index)
    {
        duel.NegatedChainIndexList.Add(index);
        for (int i = duel.CurrentChain.Count; i > 0; --i)
        {
            duel.SolvingChainIndex = i;
            ai.OnChainSolved(i);
        }
        ai.OnChainEnd();
        duel.SolvingChainIndex = 0;
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.NegatedChainIndexList.Clear();
        duel.LastChainPlayer = -1;
        duel.ChainTargets.Clear();
    }

    private static Deck PrimiteList(Deck stock)
    {
        var deck = new Deck();
        foreach (var card in stock.Cards.Where(c => c.Id != 93437091))
            deck.Cards.Add(card);
        foreach (int id in new[] { 63198739, 56506740, 29095457 })
            deck.Cards.Add(NamedCard.Get(id));
        foreach (var card in stock.ExtraCards)
            deck.ExtraCards.Add(card);
        return deck;
    }

    private static void PlannerChecks(Deck deck)
    {
        const int sageId = 8240199, maidenId = 17947697, wishesId = 80326401, ash = 14558127;
        const int berylId = 63198739, lodeId = 56506740;
        Duel duel;
        GameAI ai = PlanningBot(deck, out duel, sageId, wishesId, ash, Impermanence, Impermanence);
        ClientField bot = duel.Fields[0];
        var sage = bot.Hand[0];
        var wishes = bot.Hand[1];
        Check("Recognize the exact stock list", (bool)Private(ai, "_stock") && !(bool)Private(ai, "_variant"));
        var offer = IdleOffer(duel, sage, wishes);
        var chosen = ai.OnSelectIdleCmd(offer);
        var before = Private(ai, "_prediction");
        Check("Sage normal first preserves the Wishes recovery",
            chosen.Action == MainPhaseAction.MainAction.Summon && chosen.Index == 0 && before != null);
        Check("No rejected activation pays its cost",
            bot.Hand.Count == 5 && bot.Deck.Count == 35 && !ai.HaveSelectedCards());
        NormalSummoned(ai, duel, sage);
        Check("Sage commits a search before Veiler", ai.OnSelectEffectYn(sage, sage.Id * 16));
        AddLink(ai, duel, sage, sage.Id * 16);
        var veiler = Card(97268402, CardLocation.Hand);
        veiler.Controller = 1;
        AddLink(ai, duel, veiler, -1);
        duel.ChainTargets.Add(sage);
        Negated(duel, ai, 1);
        Check("Veiler invalidates the search and forecast", Private(ai, "_prediction") == null && !ai.HaveSelectedCards());
        offer = IdleOffer(duel, null, wishes);
        chosen = ai.OnSelectIdleCmd(offer);
        var after = Private(ai, "_prediction");
        Check("Use the real Wishes after Veiler", chosen.Action == MainPhaseAction.MainAction.Activate &&
            chosen.Index == 0 && after != null && !ReferenceEquals(before, after));
        Check("No fictitious Maiden or paid discard before the prompt",
            !bot.HasInHand(maidenId) && bot.Hand.Contains(wishes) && bot.Hand.Count == 4);
        bot.Hand.Remove(wishes);
        wishes.Location = CardLocation.SpellZone;
        bot.SpellZone[0] = wishes;
        AddLink(ai, duel, wishes, wishes.Id * 16);
        var copies = bot.Hand.Where(c => c.Id == Impermanence).ToList();
        var payment = Choose(ai, HintMsg.Discard, bot.Hand[0], copies[0], copies[1]);
        Check("Discard only an offered duplicate", copies.Contains(payment));
        bot.Hand.Remove(payment);
        payment.Location = CardLocation.Grave;
        bot.Graveyard.Add(payment);
        ai.OnMove(payment, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
        var blossom = Card(ash, CardLocation.Hand);
        blossom.Controller = 1;
        AddLink(ai, duel, blossom, -1);
        Negated(duel, ai, 1);
        Check("Failed Wishes keeps the discard spent without adding phantom cards",
            Private(ai, "_prediction") == null && bot.Graveyard.Contains(payment) && bot.Hand.Count == 2 &&
            !bot.HasInHand(maidenId) && !ai.HaveSelectedCards());
        offer = IdleOffer(duel, null);
        offer.SpecialSummonableCards.Add(bot.ExtraDeck.First(c => c.Id == Spirit));
        Check("A fresh Link offer recovers the negated Sage",
            ai.OnSelectIdleCmd(offer).Action == MainPhaseAction.MainAction.SpSummon);
        ai.CleanSelectMaterials();

        var primite = PrimiteList(deck);
        ai = PlanningBot(primite, out duel, sageId, berylId, ash, 94145021, 97268402);
        bot = duel.Fields[0];
        Check("Three specific replacements select Primite", primite.Cards.Count == 40 &&
            primite.ExtraCards.Count == 15 && (bool)Private(ai, "_variant") && !(bool)Private(ai, "_stock"));
        offer = IdleOffer(duel, bot.Hand[0]);
        bot.Hand[1].ActionIndex[(int)MainPhaseAction.MainAction.Summon] = 1;
        offer.SummonableCards.Add(bot.Hand[1]);
        chosen = ai.OnSelectIdleCmd(offer);
        Check("Beryl before Sage reserves the Mausoleum normal",
            chosen.Action == MainPhaseAction.MainAction.Summon && chosen.Index == 1 && Private(ai, "_prediction") != null);
        var beryl = bot.Hand[1];
        NormalSummoned(ai, duel, beryl);
        Check("Variant Beryl accepts placement", ai.OnSelectEffectYn(beryl, beryl.Id * 16));
        AddLink(ai, duel, beryl, beryl.Id * 16);
        duel.SolvingChainIndex = 1;
        var lode = Card(lodeId, CardLocation.Deck);
        Check("Use an actual offered Lode", Choose(ai, HintMsg.Set, Card(29095457, CardLocation.Deck), lode) == lode);
        var malformed = PrimiteList(deck);
        malformed.Cards[39] = NamedCard.Get(93437091);
        ai = PlanningBot(malformed, out duel);
        Check("Missing Drillbeam leaves the custom list outside both exact planners",
            !(bool)Private(ai, "_stock") && !(bool)Private(ai, "_variant"));

        ai = PlanningBot(deck, out duel, maidenId, ash, 94145021, 97268402, 24224830);
        bot = duel.Fields[0];
        offer = IdleOffer(duel, bot.Hand[0], bot.Hand[0]);
        chosen = ai.OnSelectIdleCmd(offer);
        Check("Maiden sends itself instead of consuming the Normal Summon",
            chosen.Action == MainPhaseAction.MainAction.Activate && Private(ai, "_prediction") != null);
        var type = ai.Executor.GetType();
        const System.Reflection.BindingFlags instance = System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Instance;
        var choose = type.GetMethod("ChooseLine", instance);
        var gate = (System.Threading.SemaphoreSlim)type.GetField("SearchSlots",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
        int permits = gate.CurrentCount;
        int held = 0;
        try
        {
            while (gate.Wait(0))
                held++;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var expired = choose.Invoke(ai.Executor, new object[] { offer });
            watch.Stop();
            Check("Waiting for a busy planner observes the shared deadline",
                expired == null && gate.CurrentCount == 0 && watch.ElapsedMilliseconds < 1000);
        }
        finally
        {
            if (held > 0)
                gate.Release(held);
        }
        Check("Expired work does not leak or over-release permits", permits > 0 && gate.CurrentCount == permits);
        type.GetMethod("OnDisconnected", instance).Invoke(ai.Executor, new object[] { null });
        Check("Disconnect cancels pending and future plans", Private(ai, "_prediction") == null &&
            choose.Invoke(ai.Executor, new object[] { offer }) == null && gate.CurrentCount == permits);
    }

    private static Deck SoraList(Deck stock)
    {
        var deck = new Deck();
        foreach (var card in stock.Cards)
            deck.Cards.Add(card);
        foreach (var card in stock.ExtraCards)
            deck.ExtraCards.Add(card);
        foreach (int id in new[] { 89604813, 59822133 })
            deck.ExtraCards.Remove(deck.ExtraCards.First(c => c.Id == id));
        deck.ExtraCards.Add(NamedCard.Get(29053656));
        deck.ExtraCards.Add(NamedCard.Get(24361622));
        return deck;
    }

    private static void SoraChecks(Deck stock)
    {
        Duel duel;
        Deck list = SoraList(stock);
        // The first dispatcher call includes JIT compilation and can reach the
        // live deadline under load. It must still take the legal Sage normal.
        GameAI cold = PlanningBot(list, out duel, 8240199, 14558127, 97268402, Impermanence, 23434538);
        Check("A cold Sage normal is legal even on a planner timeout",
            cold.OnSelectIdleCmd(IdleOffer(duel, duel.Fields[0].Hand[0])).Action == MainPhaseAction.MainAction.Summon);
        Console.WriteLine("Cold Sage forecast present = " + (Private(cold, "_prediction") != null));
        GameAI ai = PlanningBot(list, out duel, 8240199, 14558127, 97268402, Impermanence, 23434538);
        Check("The exact Sora Extra Deck selects a separate route",
            (bool)Private(ai, "_sora") && !(bool)Private(ai, "_stock") && !(bool)Private(ai, "_variant"));
        var main = IdleOffer(duel, duel.Fields[0].Hand[0]);
        Check("Sora starts Sage through the same legal offer and prediction",
            ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Summon && Private(ai, "_prediction") != null);
        const int quetz = 29053656;
        Check("Quetzalcoatl chooses attack when the mask offers both positions",
            ai.OnSelectPosition(quetz, new[] { CardPosition.FaceUpDefence, CardPosition.FaceUpAttack }) ==
            CardPosition.FaceUpAttack);
        Check("A defense-only Quetzalcoatl mask cannot be overridden",
            ai.OnSelectPosition(quetz, new[] { CardPosition.FaceUpDefence }) == CardPosition.FaceUpDefence);
        Check("Quetzalcoatl respects the one open main zone",
            ai.Executor.OnSelectPlace(quetz, 0, CardLocation.MonsterZone, 1 << 3) == 1 << 3);
        Check("Sora retains the available Extra Monster Zone for Seal",
            ai.Executor.OnSelectPlace(24361622, 0, CardLocation.MonsterZone, (1 << 5) | (1 << 2)) == 1 << 5);

        ai = PlanningBot(list, out duel);
        var bot = duel.Fields[0];
        var maiden = bot.MonsterZone[0] = Card(17947697, CardLocation.MonsterZone);
        var veiler = Card(97268402, CardLocation.Grave);
        var sage = Card(8240199, CardLocation.Grave);
        foreach (var card in new[] { veiler, sage })
        {
            typeof(ClientCard).GetProperty("Level").SetValue(card, 1, null);
            typeof(ClientCard).GetProperty("Attribute").SetValue(card, (int)CardAttribute.Light, null);
            bot.Graveyard.Add(card);
        }
        var mausoleum = bot.SpellZone[5] = Card(24382602, CardLocation.SpellZone);
        AddLink(ai, duel, mausoleum, 0);
        duel.ChainTargets.Add(maiden);
        Check("Sora Maiden can revive a tuner in response to Mausoleum",
            ai.OnSelectEffectYn(maiden, maiden.Id * 16 + 2));
        AddLink(ai, duel, maiden, maiden.Id * 16 + 2);
        duel.SolvingChainIndex = 2;
        Check("Revive Sage ahead of the earlier discarded Veiler for the natural Synchro",
            Choose(ai, HintMsg.SpSummon, veiler, sage) == sage);

        list.ExtraCards[14] = NamedCard.Get(59822133);
        ai = PlanningBot(list, out duel);
        Check("A Quetzalcoatl list without Seal cannot claim the full route",
            !(bool)Private(ai, "_sora") && !(bool)Private(ai, "_stock") && !(bool)Private(ai, "_variant"));
        list = PrimiteList(stock);
        var extra = SoraList(stock);
        for (int i = 0; i < list.ExtraCards.Count; ++i)
            list.ExtraCards[i] = extra.ExtraCards[i];
        ai = PlanningBot(list, out duel);
        Check("A mixed Primite and Sora build cannot use either exact forecast",
            !(bool)Private(ai, "_sora") && !(bool)Private(ai, "_stock") && !(bool)Private(ai, "_variant"));
    }

    private static void RecoveryChoice(Deck deck, bool recovered, bool hand, int valley, bool disabled, bool summon)
    {
        Duel duel;
        var ai = PlanningBot(deck, out duel, 17947697, 80326401, 97268402, 97268402, 94145021);
        var bot = duel.Fields[0];
        var light = bot.SpellZone[1] = Card(TrueLight, CardLocation.SpellZone);
        var spirit = bot.MonsterZone[0] = Card(59822133, CardLocation.MonsterZone);
        bot.ExtraDeck.Remove(bot.ExtraDeck.First(c => c.Id == spirit.Id));
        if (recovered)
        {
            ai.Executor.GetType().GetField("_recoveryTurn", System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance).SetValue(ai.Executor, 1);
        }
        duel.Turn = 2;
        duel.Player = 1;
        duel.Phase = DuelPhase.Standby;
        ai.OnNewTurn();
        ai.OnNewPhase();
        bot.Graveyard.Add(Card(BlueEyes, CardLocation.Grave));
        bot.Graveyard.Add(Card(Spirit, CardLocation.Grave));
        bot.MonsterZone[1] = Card(8240199, CardLocation.MonsterZone);
        bot.MonsterZone[1].Sequence = 1;
        if (hand)
            bot.Hand.Add(Card(BlueEyes, CardLocation.Hand));
        if (valley >= 0)
        {
            var field = duel.Fields[valley].SpellZone[5] = Card(47355498, CardLocation.SpellZone);
            field.Controller = valley;
            field.Sequence = 5;
            if (disabled)
                typeof(ClientCard).GetProperty("Disabled").SetValue(field, 1, null);
        }
        int pick = ai.OnSelectChain(new[] { spirit, light }, new[] { spirit.Id * 16 + 1, TrueLight * 16 }, new[] { false, false });
        int option = pick == 1 ? ai.OnSelectOption(new[] { TrueLight * 16 + 1, TrueLight * 16 + 2 }) : -1;
        string key = " recovery " + recovered + " hand " + hand + " Necrovalley controller " + valley + " disabled " + disabled;
        Check("True Light chooses a live mode" + key, option == (summon ? 0 : 1));
        if (option == 0 && summon)
        {
            var offered = hand ? bot.Hand.First(c => c.Id == BlueEyes) : bot.Graveyard[0];
            Check("True Light takes the offered Dragon" + key, Choose(ai, HintMsg.SpSummon, offered) == offered);
        }
    }

    private static void CombatChoice(Deck deck, int attackerId, int life, CardPosition position,
        bool before, bool offered, bool lethal, int prevention = 0, bool negated = false)
    {
        Duel duel;
        var ai = PlanningBot(deck, out duel);
        duel.Turn = 3;
        duel.Player = 0;
        duel.Phase = DuelPhase.BattleStep;
        ai.OnNewTurn();
        ai.OnNewPhase();
        duel.Fields[1].LifePoints = life;
        if (prevention != 0)
        {
            var trap = Card(prevention, CardLocation.SpellZone);
            trap.Controller = 1;
            AddLink(ai, duel, trap, prevention * 16);
            duel.SolvingChainIndex = 1;
            if (negated)
                duel.NegatedChainIndexList.Add(1);
            ai.OnChainSolved(1);
            ai.OnChainEnd();
            duel.CurrentChain.Clear();
            duel.CurrentChainInfo.Clear();
            duel.NegatedChainIndexList.Clear();
            duel.SolvingChainIndex = 0;
            duel.LastChainPlayer = -1;
        }
        var boss = duel.Fields[0].MonsterZone[0] = Card(attackerId, CardLocation.MonsterZone);
        var wall = duel.Fields[1].MonsterZone[0] = Card(46986414, CardLocation.MonsterZone);
        var weak = Card(91152256, CardLocation.MonsterZone);
        wall.Controller = weak.Controller = 1;
        weak.Sequence = 1;
        weak.Position = (int)position;
        if (before)
            duel.Fields[1].MonsterZone[1] = weak;
        var battle = new BattlePhase { CanMainPhaseTwo = true };
        battle.AttackableCards.Add(boss);
        var action = ai.OnSelectBattleCmd(battle);
        duel.Fields[1].MonsterZone[1] = weak;
        var pool = offered ? new[] { wall, weak } : new[] { wall };
        var chosen = ai.OnSelectCard(pool, 1, 1, HintMsg.AttackTarget, true);
        string key = " with " + attackerId + " vs " + life + " LP, " + position + ", initially visible " +
            before + ", legal " + offered + ", prevention " + prevention + ", negated " + negated;
        Check("Attack and recheck the legal defenders" + key, action.Action == BattlePhaseAction.BattleAction.Attack &&
            chosen != null && chosen.Count == 1 && chosen[0] == (lethal ? weak : wall));
    }

    private static void BattleChecks(Deck deck)
    {
        CombatChoice(deck, BlueEyes, 1200, CardPosition.FaceUpAttack, true, true, true);
        CombatChoice(deck, BlueEyes, 1600, CardPosition.FaceUpAttack, true, true, true);
        CombatChoice(deck, BlueEyes, 1601, CardPosition.FaceUpAttack, true, true, false);
        CombatChoice(deck, BlueEyes, 2600, CardPosition.FaceUpAttack, true, true, false);
        CombatChoice(deck, BlueEyes, 1200, CardPosition.FaceUpDefence, true, true, false);
        CombatChoice(deck, BlueEyes, 1200, CardPosition.FaceDownDefence, true, true, false);
        CombatChoice(deck, BlueEyes, 1200, CardPosition.FaceUpAttack, true, false, false);
        CombatChoice(deck, BlueEyes, 1200, CardPosition.FaceUpAttack, false, true, true);
        CombatChoice(deck, BlueEyes, 1200, CardPosition.FaceUpAttack, true, true, false, 12607053);
        CombatChoice(deck, BlueEyes, 1200, CardPosition.FaceUpAttack, true, true, true, 12607053, true);
        CombatChoice(deck, BlueEyes, 1200, CardPosition.FaceUpAttack, true, true, false, 33782437);
    }

    private static void ResolveLight(GameAI ai, Duel duel)
    {
        duel.SolvingChainIndex = 1;
        ai.OnChainSolved(1);
        ai.OnChainEnd();
        duel.CurrentChain.Clear();
        duel.CurrentChainInfo.Clear();
        duel.SolvingChainIndex = 0;
        duel.LastChainPlayer = -1;
    }

    private static void ColossusRecovery(Deck deck, bool faceDown, bool spent, bool full)
    {
        const int roar = 17725109, majesty = 43219114;
        Duel duel;
        var initial = new List<int> { JetDragon, 55410871, 67886896, 80326401, 42141493,
            97268402, 24382602, majesty, TrueLight };
        if (spent)
            initial.Add(roar);
        var ai = PlanningBot(deck, out duel, initial.ToArray());
        var bot = duel.Fields[0];
        var enemy = duel.Fields[1];
        duel.Turn = 4;
        duel.Player = 0;
        duel.Phase = DuelPhase.Main1;
        ai.OnNewTurn();
        ai.OnNewPhase();
        foreach (var card in bot.Hand.Skip(4).ToList())
        {
            bot.Hand.Remove(card);
            if (card.Id == TrueLight)
            {
                card.Location = CardLocation.SpellZone;
                card.Sequence = 3;
                card.Position = (int)(faceDown ? CardPosition.FaceDownDefence : CardPosition.FaceUpAttack);
                bot.SpellZone[3] = card;
            }
            else if (card.Id == majesty)
            {
                card.Location = CardLocation.Removed;
                bot.Banished.Add(card);
            }
            else
            {
                card.Location = CardLocation.Grave;
                bot.Graveyard.Add(card);
            }
        }
        if (full)
        {
            for (int i = 0; i < 5; ++i)
            {
                if (i == 3)
                    continue;
                var blocker = bot.SpellZone[i] = Card(i < 2 ? Impermanence : 24224830, CardLocation.SpellZone);
                blocker.Position = (int)CardPosition.FaceDownDefence;
                blocker.Sequence = i;
            }
        }
        int[] monsters = { 22734799, 7894706, 15291624, 70636044, 96345184, 0, 29301450 };
        for (int i = 0; i < monsters.Length; ++i)
        {
            if (monsters[i] == 0)
                continue;
            var monster = enemy.MonsterZone[i] = Card(monsters[i], CardLocation.MonsterZone);
            monster.Sequence = i;
            monster.Controller = 1;
            if (i == 4)
                monster.Position = (int)CardPosition.FaceUpDefence;
            if (i == 3)
            {
                monster.RawOverlays.Add(0);
                monster.RawOverlays.Add(0);
            }
        }
        foreach (int i in new[] { 1, 2, 3, 5 })
        {
            var spell = enemy.SpellZone[i] = Card(i == 5 ? 65861210 : 1259915, CardLocation.SpellZone);
            spell.Sequence = i;
            spell.Controller = 1;
        }
        string label = faceDown ? "after a separate flip" : "with True Light already active";
        var light = bot.SpellZone[3];
        var main = IdleOffer(duel, null, light);
        main.CanBattlePhase = true;
        main.SpellSetableCards.Add(bot.Hand.Last());
        main.ActivableDescs[0] = faceDown ? 0 : TrueLight * 16;
        var action = ai.OnSelectIdleCmd(main);
        if (spent || full)
        {
            Check(spent ? "A spent Roar is unavailable under Colossus" : "A full back row leaves no Roar zone",
                action.Action != MainPhaseAction.MainAction.Activate && !ai.HaveSelectedCards());
            return;
        }
        if (faceDown)
        {
            Check("Flip True Light without queuing a premature target", action.Action == MainPhaseAction.MainAction.Activate &&
                !ai.HaveSelectedCards());
            light.Position = (int)CardPosition.FaceUpAttack;
            AddLink(ai, duel, light, 0);
            ResolveLight(ai, duel);
            Check("Flipping the Trap leaves its once-per-turn effect live",
                !((HashSet<int>)Private(ai, "_used")).Contains(TrueLight));
            main = IdleOffer(duel, null, light);
            main.ActivableDescs[0] = TrueLight * 16;
            action = ai.OnSelectIdleCmd(main);
        }
        Check("Use the unrestricted set mode " + label, action.Action == MainPhaseAction.MainAction.Activate);
        if (action.Action != MainPhaseAction.MainAction.Activate)
            return;
        AddLink(ai, duel, light, TrueLight * 16);
        duel.SolvingChainIndex = 1;
        var setRoar = Card(roar, CardLocation.Deck);
        Check("Set the actual offered Roar under Colossus " + label,
            Choose(ai, HintMsg.Set, Card(80326401, CardLocation.Deck), setRoar) == setRoar);
        setRoar.Sequence = 2;
        setRoar.Location = CardLocation.SpellZone;
        setRoar.Position = (int)CardPosition.FaceDownDefence;
        bot.SpellZone[2] = setRoar;
        ResolveLight(ai, duel);
        Check("Only the effect spends True Light " + label, ((HashSet<int>)Private(ai, "_used")).Contains(TrueLight));
        main = IdleOffer(duel, null, setRoar);
        main.ActivableDescs[0] = roar * 16;
        Check("Activate the newly set Normal Spell " + label,
            ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate);
        AddLink(ai, duel, setRoar, roar * 16);
        duel.SolvingChainIndex = 1;
        var vanilla = Card(BlueEyes, CardLocation.Deck);
        Check("Select the offered Blue-Eyes for Roar " + label,
            Choose(ai, HintMsg.SpSummon, vanilla) == vanilla);
    }

    // Start from named stock cards outside the Deck, then put them in their
    // observed zones. PlanningBot subtracts exactly these copies from tracking.
    private static ClientCard MoveFromHand(ClientField bot, int id, CardLocation destination, int slot = 0)
    {
        var card = bot.Hand.First(c => c.IsCode(id));
        bot.Hand.Remove(card);
        card.Location = destination;
        card.Sequence = slot;
        if (destination == CardLocation.Grave)
            bot.Graveyard.Add(card);
        else if (destination == CardLocation.Removed)
            bot.Banished.Add(card);
        else if (destination == CardLocation.MonsterZone)
            bot.MonsterZone[slot] = card;
        else if (destination == CardLocation.SpellZone)
            bot.SpellZone[slot] = card;
        else
            throw new ArgumentOutOfRangeException("destination");
        return card;
    }

    private static ClientCard OpposingMonster(Duel duel, int id, int slot)
    {
        var monster = duel.Fields[1].MonsterZone[slot] = Card(id, CardLocation.MonsterZone);
        monster.Sequence = slot;
        monster.Controller = 1;
        return monster;
    }

    private static void PutValley(Duel duel, bool disabled)
    {
        var field = duel.Fields[1].SpellZone[5] = Card(47355498, CardLocation.SpellZone);
        field.Controller = 1;
        field.Sequence = 5;
        if (disabled)
            typeof(ClientCard).GetProperty("Disabled").SetValue(field, 1, null);
    }

    private static void SageRecovery(Deck deck, bool disabled, bool offered)
    {
        const int sage = 8240199, kaiba = 67768675, maiden = 17947697, fusion = 71143015;
        Duel duel;
        GameAI ai = PlanningBot(deck, out duel, maiden, sage, BlueEyes, fusion, kaiba, TrueLight, maiden, 55410871, 80326401);
        var bot = duel.Fields[0];
        var target = bot.Hand.First(c => c.Id == kaiba);
        NormalSummoned(ai, duel, target);
        target.Sequence = 0;
        MoveFromHand(bot, TrueLight, CardLocation.SpellZone);
        foreach (int id in new[] { maiden, 55410871, 80326401 })
            MoveFromHand(bot, id, CardLocation.Grave);
        if (disabled)
            typeof(ClientCard).GetProperty("Disabled").SetValue(target, 1, null);
        var source = bot.Hand.First(c => c.Id == sage);
        var spell = bot.Hand.First(c => c.Id == fusion);
        var main = offered ? IdleOffer(duel, null, source, spell) : IdleOffer(duel, null, spell);
        main.SpellSetableCards.Add(spell);
        var action = ai.OnSelectIdleCmd(main);
        bool activated = offered && action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0;
        if (!disabled || !offered)
        {
            Check("Preserve Kaibaman when disabled " + disabled + " and Sage offered " + offered,
                !activated && (offered || action.Action != MainPhaseAction.MainAction.Activate));
            return;
        }
        Check("A disabled Kaibaman lets Sage recover before setting Fusion", activated);
        if (!activated)
            return;
        MoveFromHand(bot, sage, CardLocation.Grave);
        ai.OnMove(source, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
        Check("Pay Sage first, then target the actual disabled monster", Choose(ai, HintMsg.ToGrave, target) == target);
        AddLink(ai, duel, source, 0);
        duel.ChainTargets.Add(target);
        duel.SolvingChainIndex = 1;
        bot.MonsterZone[0] = null;
        target.Location = CardLocation.Grave;
        bot.Graveyard.Add(target);
        ai.OnMove(target, 0, (int)CardLocation.MonsterZone, 0, (int)CardLocation.Grave);
        var dragon = Card(BlueEyes, CardLocation.Deck);
        Check("Sage converts Kaibaman into a vanilla Dragon over Jet",
            Choose(ai, HintMsg.SpSummon, Card(JetDragon, CardLocation.Deck), dragon) == dragon);
    }

    private static void DeepEyesRecovery(Deck deck, bool protect)
    {
        const int crossout = 65681983, deep = 67886896, veiler = 97268402, ash = 14558127;
        Duel duel;
        GameAI ai = PlanningBot(deck, out duel, crossout, deep, veiler, 42141493, deep);
        var bot = duel.Fields[0];
        var maxx = Card(23434538, CardLocation.Hand);
        maxx.Controller = 1;
        AddLink(ai, duel, maxx, 0);
        ResolveLight(ai, duel);
        var source = bot.Hand[1];
        var main = IdleOffer(duel, bot.Hand[2], source, bot.Hand[4], bot.Hand[0]);
        main.ActivableDescs[0] = main.ActivableDescs[1] = 67886895 * 16;
        var action = ai.OnSelectIdleCmd(main);
        Check("Deep-Eyes starts under resolved Maxx C with protection " + protect,
            action.Action == MainPhaseAction.MainAction.Activate && action.Index < 2);
        if (action.Action != MainPhaseAction.MainAction.Activate || action.Index >= 2)
            return;
        source = main.ActivableCards[action.Index];
        bot.Hand.Remove(source);
        source.Location = CardLocation.Grave;
        bot.Graveyard.Add(source);
        ai.OnMove(source, 0, (int)CardLocation.Hand, 0, (int)CardLocation.Grave);
        AddLink(ai, duel, source, 67886895 * 16);
        var answer = Card(ash, CardLocation.Hand);
        answer.Controller = 1;
        AddLink(ai, duel, answer, 0);
        if (!protect)
        {
            Negated(duel, ai, 1);
            Check("A stopped Deep-Eyes leaves no queued search", Private(ai, "_source") == null && !ai.HaveSelectedCards());
            return;
        }
        Check("Protect the discarded Deep-Eyes from Ash", ai.OnSelectEffectYn(bot.Hand[0], 0));
        var counter = MoveFromHand(bot, crossout, CardLocation.SpellZone);
        AddLink(ai, duel, counter, 0);
        Check("Crossout announces the public Ash", ai.OnAnnounceCard(new[] { ash, veiler, 8240199 }) == ash);
        duel.SolvingChainIndex = 3;
        var cost = Card(ash, CardLocation.Deck);
        Check("Crossout uses the offered Deck copy", Choose(ai, HintMsg.Remove, cost) == cost);
        cost.Location = CardLocation.Removed;
        bot.Banished.Add(cost);
        ai.OnMove(cost, 0, (int)CardLocation.Deck, 0, (int)CardLocation.Removed);
        ai.OnChainSolved(3);
        duel.SolvingChainIndex = 2;
        duel.NegatedChainIndexList.Add(2);
        ai.OnChainSolved(2);
        duel.SolvingChainIndex = 1;
        var tuners = new[] { veiler, 67768675, 17947697, 17947697, 17947697, 8240199, 8240199, 8240199 }
            .Select(id => Card(id, CardLocation.Deck)).ToArray();
        var picked = Choose(ai, HintMsg.AddToHand, tuners);
        Check("Deep-Eyes still adds a starter after Crossout resolves over Ash",
            tuners.Contains(picked) && picked.IsCode(17947697, 8240199));
    }

    private static void LateRecovery(Deck deck, bool lightRoute, bool valley)
    {
        const int rumble = 88901994, sage = 8240199, maiden = 17947697, fusion = 71143015;
        Duel duel;
        var cards = lightRoute
            ? new[] { rumble, TrueLight, fusion, 43219114, 24224830, 24382602, 94145021, 97268402, maiden, 93437091, 80326401, sage }
            : new[] { rumble, BlueEyes, fusion, BlueEyes, BlueEyes, sage, maiden, TrueLight, 17725109 };
        var ai = PlanningBot(deck, out duel, cards);
        var bot = duel.Fields[0];
        duel.Turn = 4;
        ai.OnNewTurn();
        ai.OnNewPhase();
        if (valley)
            PutValley(duel, false);
        var spell = bot.Hand[0];
        var quick = MoveFromHand(bot, fusion, CardLocation.SpellZone);
        quick.Position = (int)CardPosition.FaceDownDefence;
        OpposingMonster(duel, 5041348, 0);
        if (lightRoute)
        {
            bot.LifePoints = 1700;
            OpposingMonster(duel, 20001443, 1);
            OpposingMonster(duel, 78917791, 2);
            var light = MoveFromHand(bot, TrueLight, CardLocation.SpellZone, 1);
            MoveFromHand(bot, 43219114, CardLocation.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
            MoveFromHand(bot, 24224830, CardLocation.SpellZone, 3).Position = (int)CardPosition.FaceDownDefence;
            MoveFromHand(bot, 24382602, CardLocation.SpellZone, 5);
            foreach (int id in new[] { 94145021, 97268402, maiden, 93437091, 80326401, sage })
                MoveFromHand(bot, id, CardLocation.Grave);
            var link = bot.ExtraDeck.First(c => c.Id == Spirit);
            bot.ExtraDeck.Remove(link);
            link.Location = CardLocation.Removed;
            bot.Banished.Add(link);
            var main = IdleOffer(duel, null, spell, light);
            main.ActivableDescs[0] = rumble * 16;
            main.ActivableDescs[1] = TrueLight * 16;
            main.CanBattlePhase = true;
            var action = ai.OnSelectIdleCmd(main);
            bool acted = action.Action == MainPhaseAction.MainAction.Activate && action.Index == 1;
            Check("Turn four uses the last back row slot for True Light's Roar while searches remain legal", acted);
            if (!acted)
                return;
            AddLink(ai, duel, light, TrueLight * 16);
            duel.SolvingChainIndex = 1;
            var roar = Card(17725109, CardLocation.Deck);
            Check("True Light sets the offered Roar after Spirit was banished", Choose(ai, HintMsg.Set, roar) == roar);
            return;
        }
        OpposingMonster(duel, 9464441, 1);
        OpposingMonster(duel, 69248256, 2);
        foreach (int id in new[] { BlueEyes, BlueEyes, sage, TrueLight, 17725109 })
            MoveFromHand(bot, id, CardLocation.Grave);
        MoveFromHand(bot, maiden, CardLocation.Removed);
        var offer = IdleOffer(duel, null, quick, spell);
        offer.ActivableDescs[1] = rumble * 16;
        offer.CanBattlePhase = true;
        var pick = ai.OnSelectIdleCmd(offer);
        bool activated = pick.Action == MainPhaseAction.MainAction.Activate && pick.Index == 1;
        Check("Turn four Rumble can defend with Sage when Maiden is banished, Valley active " + valley, activated != valley);
        if (activated && !valley)
        {
            var tuner = bot.Graveyard.First(c => c.Id == sage);
            Check("Rumble targets the offered Sage before resolution", Choose(ai, HintMsg.SpSummon, tuner) == tuner);
        }
    }

    private static void GraveChoices(Deck deck, bool disabled)
    {
        const int maiden = 17947697, rumble = 88901994, fusion = 71143015, chaos = 55410871, ultimate = 23995346;
        Duel duel;
        var ai = PlanningBot(deck, out duel, rumble, maiden, BlueEyes);
        var bot = duel.Fields[0];
        PutValley(duel, disabled);
        var tuner = MoveFromHand(bot, maiden, CardLocation.Grave);
        var dragon = MoveFromHand(bot, BlueEyes, CardLocation.MonsterZone);
        duel.LastSummonedCards.Add(dragon);
        string label = " with Necrovalley disabled " + disabled;
        Check("Maiden revives on Blue-Eyes" + label, ai.OnSelectEffectYn(tuner, maiden * 16 + 1) == disabled);

        ai = PlanningBot(deck, out duel, rumble, maiden, BlueEyes);
        bot = duel.Fields[0];
        PutValley(duel, disabled);
        MoveFromHand(bot, maiden, CardLocation.Grave);
        MoveFromHand(bot, BlueEyes, CardLocation.MonsterZone);
        var main = IdleOffer(duel, null, bot.Hand[0]);
        main.ActivableDescs[0] = rumble * 16;
        Check("Rumble recovers a tuner alongside the vanilla Dragon" + label,
            (ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate) == disabled);

        foreach (bool field in new[] { false, true })
        {
            ai = PlanningBot(deck, out duel, fusion, chaos);
            bot = duel.Fields[0];
            PutValley(duel, disabled);
            var material = bot.ExtraDeck.First(c => c.Id == ultimate);
            bot.ExtraDeck.Remove(material);
            if (field)
            {
                material.Location = CardLocation.MonsterZone;
                bot.MonsterZone[0] = material;
            }
            else
            {
                material.Location = CardLocation.Grave;
                bot.Graveyard.Add(material);
            }
            var action = ai.OnSelectIdleCmd(IdleOffer(duel, null, bot.Hand[0]));
            Check("Ultimate Fusion for Magia, Ultimate Dragon on field " + field + label,
                (action.Action == MainPhaseAction.MainAction.Activate) == (field || disabled));
        }
    }

    private static void RoarOrigin(Deck deck, bool disabled, CardLocation origin, bool faceDown)
    {
        const int roar = 17725109;
        Duel duel;
        var cards = new List<int> { roar, BlueEyes, BlueEyes };
        if (origin != CardLocation.Deck)
            cards.Add(BlueEyes);
        var ai = PlanningBot(deck, out duel, cards.ToArray());
        var bot = duel.Fields[0];
        PutValley(duel, disabled);
        MoveFromHand(bot, BlueEyes, CardLocation.Grave);
        MoveFromHand(bot, BlueEyes, CardLocation.Grave);
        ClientCard offered = origin == CardLocation.Deck ? Card(BlueEyes, origin) : MoveFromHand(bot, BlueEyes, origin);
        if (faceDown)
            offered.Position = (int)CardPosition.FaceDownDefence;
        bool legal = disabled || origin == CardLocation.Deck || origin == CardLocation.Removed && !faceDown;
        // The script checks the GY before applying NecroValleyFilter at resolution.
        var main = IdleOffer(duel, null, bot.Hand[0]);
        var action = ai.OnSelectIdleCmd(main);
        string label = " from " + origin + " face down " + faceDown + " Valley disabled " + disabled;
        Check("Roar has a usable Blue-Eyes" + label, (action.Action == MainPhaseAction.MainAction.Activate) == legal);
        if (!legal || action.Action != MainPhaseAction.MainAction.Activate)
            return;
        AddLink(ai, duel, main.ActivableCards[0], roar * 16);
        duel.SolvingChainIndex = 1;
        Check("Roar selects a supplied, accessible Blue-Eyes" + label, Choose(ai, HintMsg.SpSummon, offered) == offered);
    }

    private static void LightInterruption(Deck deck, int stopped)
    {
        const int varudras = 70636044;
        Duel duel;
        var ai = PlanningBot(deck, out duel, TrueLight, BlueEyes, BlueEyes, 43219114);
        duel.Turn = 4;
        ai.OnNewTurn();
        ai.OnNewPhase();
        var bot = duel.Fields[0];
        var light = MoveFromHand(bot, TrueLight, CardLocation.SpellZone);
        light.Position = (int)CardPosition.FaceDownDefence;
        MoveFromHand(bot, BlueEyes, CardLocation.Grave);
        MoveFromHand(bot, 43219114, CardLocation.Grave);
        var hand = bot.Hand.Single();
        OpposingMonster(duel, 15291624, 0);
        var negate = OpposingMonster(duel, varudras, 1);
        negate.RawOverlays.Add(0);
        negate.RawOverlays.Add(0);
        PutValley(duel, false);
        var flip = ai.OnSelectIdleCmd(IdleOffer(duel, null, light));
        string suffix = " with Varudras stopping step " + stopped;
        Check("Flip Light for the live hand Dragon under Colossus" + suffix,
            flip.Action == MainPhaseAction.MainAction.Activate && !ai.HaveSelectedCards());
        if (flip.Action != MainPhaseAction.MainAction.Activate)
            return;
        light.Position = (int)CardPosition.FaceUpAttack;
        AddLink(ai, duel, light, 0);
        if (stopped != 1)
        {
            ResolveLight(ai, duel);
            var main = IdleOffer(duel, null, light);
            main.ActivableDescs[0] = TrueLight * 16;
            var use = ai.OnSelectIdleCmd(main);
            Check("The fresh post-flip offer is accepted" + suffix, use.Action == MainPhaseAction.MainAction.Activate);
            if (use.Action != MainPhaseAction.MainAction.Activate)
                return;
            Check("Light chooses the unblocked summon mode" + suffix,
                ai.OnSelectOption(new[] { TrueLight * 16 + 1, TrueLight * 16 + 2 }) == 0);
            AddLink(ai, duel, light, TrueLight * 16);
        }
        if (stopped == 0)
        {
            duel.SolvingChainIndex = 1;
            Check("Valley leaves the offered hand Blue-Eyes available", Choose(ai, HintMsg.SpSummon, hand) == hand);
            return;
        }
        negate.RawOverlays.RemoveAt(0);
        AddLink(ai, duel, negate, varudras * 16 + 1);
        if (stopped == 1)
        {
            bot.SpellZone[0] = null;
            light.Location = CardLocation.Grave;
            bot.Graveyard.Add(light);
            ai.OnMove(light, 0, (int)CardLocation.SpellZone, 0, (int)CardLocation.Grave);
        }
        Negated(duel, ai, 1);
        Check("No phantom summon or recovery after negation" + suffix, Private(ai, "_source") == null &&
            (int)Private(ai, "_recoveryTurn") != duel.Turn && !ai.HaveSelectedCards() &&
            ((HashSet<int>)Private(ai, "_used")).Contains(TrueLight) == (stopped == 2));
        var empty = ai.OnSelectIdleCmd(IdleOffer(duel, null));
        Check("Await a fresh legal offer" + suffix, empty.Action == MainPhaseAction.MainAction.ToEndPhase);
    }

    private static void ChainedLight(Deck deck, bool spent, bool answer)
    {
        const int roar = 17725109, wishes = 80326401;
        Duel duel;
        var cards = new List<int> { 67768675, 8240199, 71143015, 42141493, 97268402, Impermanence, 17947697, TrueLight };
        if (spent)
            cards.Add(roar);
        var ai = PlanningBot(deck, out duel, cards.ToArray());
        var bot = duel.Fields[0];
        duel.Turn = 2;
        ai.OnNewTurn();
        ai.OnNewPhase();
        foreach (var card in bot.Hand.Skip(3).Where(c => c.Id != TrueLight).ToList())
            MoveFromHand(bot, card.Id, CardLocation.Grave);
        var light = MoveFromHand(bot, TrueLight, CardLocation.SpellZone, 2);
        var calamity = OpposingMonster(duel, 50251045, 3);
        var martyr = OpposingMonster(duel, 59138498, 0);
        OpposingMonster(duel, 15291624, 2);
        OpposingMonster(duel, 96345184, 1).Position = (int)CardPosition.FaceUpDefence;
        OpposingMonster(duel, 41999284, 6);
        var paradise = duel.Fields[1].SpellZone[5] = Card(65861210, CardLocation.SpellZone);
        paradise.Controller = 1;
        paradise.Sequence = 5;
        AddLink(ai, duel, calamity, 804016721);
        AddLink(ai, duel, martyr, 946215968);
        var pick = ai.OnSelectChain(new[] { light }, new[] { TrueLight * 16 }, new[] { false });
        if (spent)
        {
            Check("Hold chained Light when Colossus blocks Wishes and Roar is spent", pick == -1 && !ai.HaveSelectedCards());
            return;
        }
        string label = " with another reply " + answer;
        Check("Chain Light after Calamity and Martyr" + label, pick == 0);
        if (pick != 0)
            return;
        AddLink(ai, duel, light, TrueLight * 16);
        if (answer)
        {
            var assault = Card(50147815, CardLocation.Grave);
            assault.Controller = 1;
            AddLink(ai, duel, assault, 802365041);
            duel.SolvingChainIndex = 4;
            ai.OnChainSolved(4);
        }
        duel.SolvingChainIndex = 3;
        var target = Card(roar, CardLocation.Deck);
        var offered = new[] { 43219114, 93437091, 93437091, 93437091, wishes, wishes, wishes }
            .Select(id => Card(id, CardLocation.Deck)).Concat(new[] { target }).ToArray();
        Check("Prefer the live set Roar to a dead Wishes under Colossus" + label, Choose(ai, HintMsg.Set, offered) == target);
    }

    private static void SoraValley(Deck stock, bool disabled)
    {
        const int quetz = 29053656, spirit = 59822133;
        Duel duel;
        var list = SoraList(stock);
        var ai = PlanningBot(list, out duel, 67886896, BlueEyes);
        var bot = duel.Fields[0];
        PutValley(duel, disabled);
        var deep = MoveFromHand(bot, 67886895, CardLocation.Grave);
        MoveFromHand(bot, BlueEyes, CardLocation.Grave);
        var dragon = bot.ExtraDeck.First(c => c.Id == spirit);
        bot.ExtraDeck.Remove(dragon);
        bot.MonsterZone[0] = dragon;
        dragon.Location = CardLocation.MonsterZone;
        string label = " with Necrovalley disabled " + disabled;
        Check("Sora Deep-Eyes in grave on sending Blue-Eyes" + label,
            ai.OnSelectEffectYn(deep, 67886895 * 16 + 1) == disabled);

        ai = PlanningBot(list, out duel);
        bot = duel.Fields[0];
        PutValley(duel, disabled);
        var wing = bot.ExtraDeck.First(c => c.Id == quetz);
        bot.ExtraDeck.Remove(wing);
        bot.MonsterZone[0] = wing;
        wing.Location = CardLocation.MonsterZone;
        duel.LastSummonedCards.Add(wing);
        dragon = bot.ExtraDeck.First(c => c.Id == spirit);
        bot.ExtraDeck.Remove(dragon);
        dragon.Location = CardLocation.Grave;
        bot.Graveyard.Add(dragon);
        Check("Sora Quetzalcoatl after Synchro Summon can revive Spirit" + label,
            ai.OnSelectEffectYn(wing, quetz * 16) == disabled);
        var partner = bot.ExtraDeck.First(c => c.Id == spirit);
        bot.ExtraDeck.Remove(partner);
        bot.MonsterZone[1] = partner;
        partner.Location = CardLocation.MonsterZone;
        partner.Sequence = 1;
        typeof(ClientCard).GetProperty("Race").SetValue(partner, (int)CardRace.Dragon, null);
        var veiler = Card(97268402, CardLocation.Hand);
        veiler.Controller = 1;
        AddLink(ai, duel, veiler, 0);
        duel.ChainTargets.Add(wing);
        Check("Sora Quetzalcoatl can still return a field Synchro to negate" + label,
            ai.OnSelectEffectYn(wing, quetz * 16 + 1));
    }

    private static void NegatedRoar(Deck deck)
    {
        const int roar = 17725109, varudras = 70636044;
        Duel duel;
        var ai = PlanningBot(deck, out duel, roar, 17947697);
        var bot = duel.Fields[0];
        var negate = OpposingMonster(duel, varudras, 0);
        negate.RawOverlays.Add(0);
        MoveFromHand(bot, 17947697, CardLocation.Grave);
        var set = MoveFromHand(bot, roar, CardLocation.SpellZone);
        set.Position = (int)CardPosition.FaceDownDefence;
        var action = ai.OnSelectIdleCmd(IdleOffer(duel, null, set));
        Check("A fresh Roar offer is usable with Varudras on board", action.Action == MainPhaseAction.MainAction.Activate);
        if (action.Action != MainPhaseAction.MainAction.Activate)
            return;
        set.Position = (int)CardPosition.FaceUpAttack;
        AddLink(ai, duel, set, roar * 16);
        negate.RawOverlays.Clear();
        AddLink(ai, duel, negate, varudras * 16 + 1);
        Negated(duel, ai, 1);
        Check("Negated Roar never creates a Dragon lock or stale summon",
            !(bool)Private(ai, "_dragonOnly") && Private(ai, "_source") == null && !ai.HaveSelectedCards());
    }

    private static void LightAfterMaiden(Deck deck, bool droll, bool empty)
    {
        const int roar = 17725109, wishes = 80326401;
        Duel duel;
        var ids = new List<int> { TrueLight, 17947697 };
        if (!empty)
            ids.AddRange(new[] { 14558127, 97268402, 23434538, Impermanence });
        var ai = PlanningBot(deck, out duel, ids.ToArray());
        var bot = duel.Fields[0];
        MoveFromHand(bot, 17947697, CardLocation.Grave);
        var light = MoveFromHand(bot, TrueLight, CardLocation.SpellZone);
        if (!empty)
        {
            var bird = Card(droll ? 94145021 : 42141493, CardLocation.Hand);
            bird.Controller = 1;
            AddLink(ai, duel, bird, bird.Id * 16);
            ResolveLight(ai, duel);
        }
        var offer = IdleOffer(duel, null, light);
        offer.ActivableDescs[0] = TrueLight * 16;
        var action = ai.OnSelectIdleCmd(offer);
        string label = empty ? " with no discard" : droll ? " under Droll" : " under Fuwalos";
        Check("Use Light after Maiden" + label, action.Action == MainPhaseAction.MainAction.Activate);
        if (action.Action != MainPhaseAction.MainAction.Activate)
            return;
        AddLink(ai, duel, light, TrueLight * 16);
        duel.SolvingChainIndex = 1;
        var target = Card(roar, CardLocation.Deck);
        Check("Set Roar directly to preserve interaction" + label,
            Choose(ai, HintMsg.Set, Card(wishes, CardLocation.Deck), Card(43219114, CardLocation.Deck), target) == target);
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
            if (!DecksManager.HasDeck("Blue-Eyes_2025") || deck == null || !deck.ExtraCards.Any(c => Card(c.Id, CardLocation.Extra).IsCode(Tyrant)) ||
                !deck.ExtraCards.Any(c => Card(c.Id, CardLocation.Extra).IsCode(Spirit)))
                throw new InvalidDataException("Supply the registered Blue-Eyes_2025 deck with Spirit and Tyrant in the Extra Deck.");
            SpiritChecks(deck);
            TyrantChecks(deck);
            GuideChecks(deck);
            RoarChecks(deck);
            PrimiteChecks(deck);
            SoraChecks(deck);
            PlannerChecks(deck);
            CrossoutChecks(deck);
            InterruptedSpirit(deck);
            RecoveryChoice(deck, false, false, 1, false, false);
            RecoveryChoice(deck, true, false, 1, false, false);
            RecoveryChoice(deck, true, false, 0, false, false);
            RecoveryChoice(deck, true, true, 1, false, true);
            RecoveryChoice(deck, true, false, 1, true, true);
            RecoveryChoice(deck, true, false, -1, false, true);
            SageRecovery(deck, true, true);
            SageRecovery(deck, false, true);
            SageRecovery(deck, true, false);
            DeepEyesRecovery(deck, true);
            DeepEyesRecovery(deck, false);
            LateRecovery(deck, true, false);
            LateRecovery(deck, false, false);
            LateRecovery(deck, false, true);
            GraveChoices(deck, true);
            GraveChoices(deck, false);
            RoarOrigin(deck, true, CardLocation.Grave, false);
            RoarOrigin(deck, false, CardLocation.Grave, false);
            RoarOrigin(deck, false, CardLocation.Deck, false);
            RoarOrigin(deck, false, CardLocation.Removed, false);
            RoarOrigin(deck, false, CardLocation.Removed, true);
            LightInterruption(deck, 0);
            LightInterruption(deck, 1);
            LightInterruption(deck, 2);
            ChainedLight(deck, false, false);
            ChainedLight(deck, false, true);
            ChainedLight(deck, true, false);
            SoraValley(deck, false);
            SoraValley(deck, true);
            NegatedRoar(deck);
            LightAfterMaiden(deck, true, false);
            LightAfterMaiden(deck, false, false);
            LightAfterMaiden(deck, false, true);
            BattleChecks(deck);
            ColossusRecovery(deck, true, false, false);
            ColossusRecovery(deck, false, false, false);
            ColossusRecovery(deck, true, true, false);
            ColossusRecovery(deck, true, false, true);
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
        Console.WriteLine("{0} {1} Blue-Eyes_2025 focused checks.", passed ? "PASS" : "FAIL", Results.Count);
        return passed ? 0 : 1;
    }
}
