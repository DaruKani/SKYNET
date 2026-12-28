// From a WindBot output directory in a Visual Studio Developer PowerShell:
// csc /langversion:6 /r:WindBot.exe /out:ClownCrewChecks.exe <path-to-this-file>
// .\ClownCrewChecks.exe <absolute-path-to-DeckWorkshop\Data\standard\cards.cdb>
// Synthetic observations only. The server supplies the legal offers in a duel.
using System;
using System.IO;
using System.Linq;
using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using YGOSharp.OCGWrapper;
using YGOSharp.OCGWrapper.Enums;
using L = YGOSharp.OCGWrapper.Enums.CardLocation;

internal static class ClownCrewChecks
{
    private static Duel _duel;
    private static GameAI _ai;
    private static int _checks;

    private static void Start()
    {
        _duel = new Duel { Turn = 1, Player = 0, Phase = DuelPhase.Main1 };
        string[] lines = File.ReadAllLines("Decks/AI_ClownCrew.ydk");
        var main = lines.TakeWhile(x => x != "#extra").Where(x => x.Length > 0 && char.IsDigit(x[0]))
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        var extra = lines.SkipWhile(x => x != "#extra").Skip(1).TakeWhile(x => x != "!side")
            .Select(x => NamedCard.Get(int.Parse(x))).ToList();
        if (main.Count != 40 || extra.Count != 15 || main.Concat(extra).Contains(null))
            throw new Exception("ClownCrew deck mismatch");
        _duel.Fields[0].Init(40, 0, 0);
        _duel.Fields[0].SetInitialDeck(main);
        _duel.Fields[1].Init(40, 0, 1);
        _duel.Fields[0].LifePoints = _duel.Fields[1].LifePoints = 8000;
        foreach (NamedCard card in extra)
            _duel.Fields[0].ExtraDeck.Add(Card(card.Id, L.Extra));
        _ai = new GameAI(new GameClient(new WindBotInfo { Chat = false }), _duel);
        _ai.Executor = new ClownCrewExecutor(_ai, _duel);
        _ai.OnNewTurn();
        _ai.OnNewPhase();
    }

    private static ClientCard Card(int id, L loc, int player = 0)
    {
        var card = new ClientCard(id, loc, 0, (int)CardPosition.FaceUpAttack) { Controller = player };
        foreach (string key in new[] { "Type", "Level", "Attack", "Defense", "Race", "Attribute" })
            typeof(ClientCard).GetProperty(key).SetValue(card, card.Data.GetType().GetProperty(key).GetValue(card.Data));
        return card;
    }

    private static ClientCard Put(int id, L loc, int seq = 0, int player = 0)
    {
        ClientCard card = Card(id, loc, player);
        _duel.AddCard(loc, card, player, seq, card.Position, id);
        return card;
    }

    private static void Link(ClientCard card, int offset = 0)
    {
        _duel.SolvingChainIndex = 0;
        _ai.OnChaining(card, card.Controller);
        _duel.LastChainPlayer = card.Controller;
        _duel.CurrentChain.Add(card);
        _duel.CurrentChainInfo.Add(new ChainInfo(card, card.Controller, card.Id * 16 + offset));
    }

    private static void End()
    {
        _ai.OnChainEnd();
        _duel.SolvingChainIndex = 0;
        _duel.CurrentChain.Clear();
        _duel.CurrentChainInfo.Clear();
        _duel.LastChainPlayer = -1;
        _duel.NegatedChainIndexList.Clear();
    }

    private static int Pick(int hint, L location, params int[] ids)
    {
        return _ai.OnSelectCard(ids.Select(id => Card(id, location)).ToList(), 1, 1, hint, false).Single().Id;
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("OK " + name);
        _checks++;
    }


    const int Cuisine=14283055, Cook=46485778, Cake=26435595, Mala=83232904, Flair=42759961, Meteor=93172951, Diabolo=31533473, Rehearsal=20448151;
    private const int Cappello = 19491080, Bianco = 82159583, Kuriboh = 41999284;
    private const int Matinee = 57847269, Soiree = 70058649, Fiends = 91237821;

    private static int Metric(string name)
    {
        var field = typeof(ClownCrewExecutor).GetField(name,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (field == null || field.FieldType != typeof(int))
            throw new Exception("Missing diagnostic " + name);
        return (int)field.GetValue(_ai.Executor);
    }

    private static MainPhase Offer(params ClientCard[] cards)
    {
        var main = _duel.MainPhase = new MainPhase { CanEndPhase = true };
        foreach (var card in cards)
        {
            main.ActivableIndexes.Add(main.ActivableCards.Count);
            main.ActivableCards.Add(card);
            main.ActivableDescs.Add(card.Id == Cappello && card.Location == L.Hand ? 1160 : card.Id * 16);
        }
        return main;
    }

    private static void Resolve(bool negated)
    {
        _duel.SolvingChainIndex = 1;
        if (negated)
            _duel.NegatedChainIndexList.Add(1);
        _ai.OnChainSolved(1);
        End();
    }

    private static void CompareStarters(bool reverse)
    {
        Start();
        var cap = Put(Cappello, L.Hand);
        var cuisine = Put(Cuisine, L.Hand, 1);
        var flair = Put(Flair, L.Hand, 2);
        Put(14558127, L.Hand, 3);
        Put(24224830, L.Hand, 4);
        var main = reverse ? Offer(flair, cap, cuisine) : Offer(cuisine, flair, cap);
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && main.ActivableCards[action.Index] == cap,
            "Choose the scale from competing starters independently of offer order");
        Check(Metric("_searchCount") > 0 && Metric("_depth") > 1 && Metric("_alternatives") > 1,
            "Compare multiple projected continuations before acting");

        _duel.Fields[0].Hand.Remove(cap);
        cap = Put(Cappello, L.SpellZone);
        _ai.OnMove(cap, 0, (int)L.Hand, 0, (int)L.SpellZone);
        Link(cap, 1160 - Cappello * 16);
        Resolve(false);
        main = Offer(cuisine, flair, cap);
        action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && main.ActivableCards[action.Index] == cap,
            "Use the live Pendulum effect after the scale is present");
        int searches = Metric("_searchCount");
        int divergences = Metric("_divergences");
        Link(cap);
        Link(Card(14558127, L.Grave, 1));
        _duel.SolvingChainIndex = 2;
        _ai.OnChainSolved(2);
        Resolve(true);
        main = Offer(cuisine, flair);
        action = _ai.OnSelectIdleCmd(main);
        Check(action.Action == MainPhaseAction.MainAction.Activate && main.ActivableCards[action.Index] == flair,
            "Replan through Flair when the Cappello send is negated");
        Check(Metric("_searchCount") > searches && Metric("_divergences") > divergences,
            "Observe the missing Finale before planning again");
    }

    private static void MeteorRecovery(bool duplicate, bool reverse)
    {
        Start();
        Put(Bianco, L.MonsterZone);
        if (duplicate)
            Put(Flair, L.MonsterZone, 1);
        Put(Matinee, L.SpellZone, 2);
        var lost = Put(Flair, L.Grave);
        var spell = Put(Mala, L.Grave, 1);
        var ritual = Put(Rehearsal, L.Grave, 2);
        Link(Put(Meteor, L.Grave, 3));
        _duel.SolvingChainIndex = 1;
        var offers = reverse ? new[] { spell, ritual, lost } : new[] { lost, spell, ritual };
        Check(_ai.OnSelectCard(offers, 1, 1, HintMsg.AddToHand, false).Single() == (duplicate ? spell : lost),
            duplicate ? "Return Malabarisme when Matinee already supplied Flair"
                : "Return Flair when the Ritual line lacks a monster");
        End();
    }

    private static void TributeChoices()
    {
        Start();
        Put(Bianco, L.Hand);
        Put(Matinee, L.SpellZone, 2);
        var flair = Put(Flair, L.MonsterZone);
        var link = Put(Kuriboh, L.MonsterZone, 5);
        var meteor = Put(Meteor, L.MonsterZone, 1);
        foreach (var card in new[] { flair, link, meteor })
            card.OpParam1 = 1;
        var pair = _ai.OnSelectTribute(new[] { flair, link, meteor }, 2, 2, HintMsg.Release, false);
        Check(pair.Count == 2 && pair.Contains(link) && pair.Contains(meteor),
            "Use Linkuriboh and Meteor while retaining the Ritual attacker");
        var one = _ai.OnSelectTribute(new[] { flair, meteor }, 1, 1, HintMsg.Release, false);
        Check(one.Single() == meteor, "The one-tribute procedure can release Meteor");
        Check(_ai.OnSelectTribute(new[] { flair }, 1, 1, HintMsg.Release, false).Single() == flair,
            "Respect a forced legal tribute after losing the intended materials");
    }

    private static void DescriptionBoundary(int id, int description, bool locked)
    {
        Start();
        var cuisine = Put(Cuisine, L.Hand);
        Link(Put(id, L.SpellZone), description - id * 16);
        Resolve(false);
        Check(_ai.OnSelectEffectYn(cuisine, Cuisine * 16) != locked,
            "Distinguish a card activation from the resolving summon effect " + description);
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(_ai.OnSelectEffectYn(cuisine, Cuisine * 16) != locked, "Carry the proper restriction through next turn");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(_ai.OnSelectEffectYn(cuisine, Cuisine * 16), "Release the restriction after its final turn");
    }

    private static void Combat(bool piercing, bool disabled, bool omitWeak, bool boosted)
    {
        Start();
        _duel.Turn = 3;
        _duel.Phase = DuelPhase.BattleStep;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var attacker = Put(Bianco, L.MonsterZone);
        _ai.OnMove(attacker, 0, (int)L.Hand, 0, (int)L.MonsterZone);
        if (boosted)
            typeof(ClientCard).GetProperty("Attack").SetValue(attacker, 3000);
        var wall = Put(piercing ? 89631139 : 46986414, L.MonsterZone, 0, 1);
        var weak = Put(piercing ? 46986414 : 91152256, L.MonsterZone, 1, 1);
        _duel.Fields[1].LifePoints = piercing ? 800 : boosted ? 1200 : 1100;
        if (piercing)
        {
            weak.Position = (int)CardPosition.FaceUpDefence;
            var support = Put(Diabolo, L.MonsterZone, 1);
            if (disabled)
                typeof(ClientCard).GetProperty("Disabled").SetValue(support, 1);
            var method = typeof(ClownCrewExecutor).GetMethod("WinningCombat",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Check(method != null && (bool)method.Invoke(_ai.Executor, new object[] { attacker, weak }) != disabled,
                disabled ? "A disabled Diabolo grants no piercing damage"
                    : "Count double piercing only for the observed Tribute Summon");
        }

        var battle = _duel.BattlePhase;
        battle.CanMainPhaseTwo = true;
        battle.AttackableCards.Add(attacker);
        var action = _ai.OnSelectBattleCmd(battle);
        Check(action.Action == BattlePhaseAction.BattleAction.Attack, "Use the sole legal attacker");
        var offers = omitWeak ? new[] { wall } : new[] { wall, weak };
        var chosen = _ai.OnSelectCard(offers, 1, 1, HintMsg.AttackTarget, true);
        if (omitWeak)
        {
            Check(piercing ? chosen.Count == 0 : chosen.Single() == wall,
                piercing ? "Cancel after losing the only safe target" : "Switch to the remaining safe legal target");
        }
        else
        {
            Check(chosen.Single() == weak,
                piercing ? "Attack the lower defense instead of Blue-Eyes" : "Prefer visible lethal over clearing Dark Magician");
        }
    }

    private static void ResponseWindow(bool useTrap)
    {
        Start();
        _duel.Player = 1;
        _duel.Turn = 2;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var boss = Put(Bianco, L.MonsterZone);
        Put(Bianco, L.Hand);
        // A Level 5 in hand makes the initial one-release Tribute Summon legal.
        Put(Cappello, L.Hand, 1);
        var trap = Put(Soiree, L.SpellZone);
        var spell = Put(Mala, L.SpellZone, 1);
        var spent = Put(Soiree, L.Grave);
        trap.Position = spell.Position = (int)CardPosition.FaceDownDefence;
        Link(Put(70368879, L.SpellZone, 0, 1));
        Check(_ai.OnSelectEffectYn(boss, Bianco * 16 + 2), "Use Biancaviso in the opponent's Main Phase");
        Link(boss, 2);
        Check(!_ai.OnSelectEffectYn(spent, Soiree * 16 + 1), "Avoid overlapping two Tribute Summon effects");
        var first = useTrap ? trap : spell;
        var second = useTrap ? spell : trap;
        Check(_ai.OnSelectEffectYn(first, first.Id * 16), "Prepare releases for the waiting Tribute Summon");
        first.Position = (int)CardPosition.FaceUpAttack;
        Link(first);
        Check(!_ai.OnSelectEffectYn(second, second.Id * 16), "Conserve the other supplier when bodies are pending");
        End();
    }

    private static void MalabarismeRecovery(int targetId, bool disabled, bool piercing, bool lethal)
    {
        Start();
        _duel.Turn = 3;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var boss = Put(Bianco, L.MonsterZone);
        _ai.OnMove(boss, 0, (int)L.Hand, 0, (int)L.MonsterZone);
        var support = Put(piercing ? Diabolo : Meteor, L.MonsterZone, 1);
        var effect = Put(Mala, L.Grave);
        var target = Put(targetId, L.MonsterZone, 0, 1);
        if (disabled)
            typeof(ClientCard).GetProperty("Disabled").SetValue(target, 1);
        if (piercing)
            target.Position = (int)CardPosition.FaceUpDefence;
        if (lethal)
        {
            if (!piercing)
                typeof(ClientCard).GetProperty("Attack").SetValue(boss, 3000);
            _duel.Fields[1].LifePoints = piercing ? 800 : 500;
        }
        var main = Offer(effect);
        main.ActivableDescs[0] = Mala * 16 + 1;
        main.CanBattlePhase = true;
        var action = _ai.OnSelectIdleCmd(main);
        bool shouldActivate = !lethal && (disabled || targetId == 46986414);
        if (!shouldActivate)
        {
            Check(action.Action != MainPhaseAction.MainAction.Activate,
                lethal ? "Do not give up visible lethal damage to return a card"
                    : "Preserve the release when the only opposing card is protected");
            return;
        }
        Check(action.Action == MainPhaseAction.MainAction.Activate && action.Index == 0,
            "Return a public threat after its protection is absent");
        _duel.RemoveCard(L.Grave, effect, 0, 0);
        _duel.AddCard(L.Removed, effect, 0, 0, effect.Position, effect.Id);
        _ai.OnMove(effect, 0, (int)L.Grave, 0, (int)L.Removed);
        var payment = _ai.OnSelectCard(new[] { boss, support }, 1, 1, HintMsg.Release, false);
        Check(payment.Single() == support, "Keep Biancaviso and release a monster with a Tribute trigger");
        _duel.RemoveCard(L.MonsterZone, support, 0, 1);
        _duel.AddCard(L.Grave, support, 0, 0, support.Position, support.Id);
        _ai.OnMove(support, 0, (int)L.MonsterZone, 0, (int)L.Grave);
        var choice = _ai.OnSelectCard(new[] { boss, target }, 1, 1, HintMsg.ReturnToHand, false);
        Check(choice.Single() == target, "Use the remaining legal enemy target after both costs");
    }

    private static void DelayedRecovery()
    {
        Start();
        Put(Bianco, L.MonsterZone);
        Put(Meteor, L.MonsterZone, 1);
        Put(46986414, L.MonsterZone, 0, 1);
        var recovery = Put(Mala, L.Grave);
        _ai.OnMove(recovery, 0, (int)L.SpellZone, 0, (int)L.Grave);
        Check(!_ai.OnSelectEffectYn(recovery, Mala * 16 + 1),
            "Do not use the graveyard effect on the turn Malabarisme was sent");
    }

    private static void BiancavisoRefill(bool droll, bool missing)
    {
        Start();
        if (droll)
        {
            Link(Card(94145021, L.Grave, 1));
            Resolve(false);
        }
        var boss = Put(Bianco, L.Hand);
        Put(14558127, L.Hand, 1);
        Put(10045474, L.Hand, 2);
        Put(97268402, L.Hand, 3);
        var spell = Put(Mala, L.Grave);
        _ai.OnMove(spell, 0, (int)L.SpellZone, 0, (int)L.Grave);
        var fiends = Put(Fiends, L.MonsterZone, 5);
        var cap = Put(Cappello, L.MonsterZone, 1);
        fiends.OpParam1 = cap.OpParam1 = 1;
        var main = Offer();
        boss.ActionIndex[0] = 0;
        main.SummonableCards.Add(boss);
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Summon,
            "Convert Malabarisme recruits into Biancaviso");
        var pair = _ai.OnSelectTribute(new[] { fiends, cap }, 2, 2, HintMsg.Release, false);
        Check(pair.Count == 2 && pair.Contains(fiends) && pair.Contains(cap),
            "Use the two offered release effects together");
        _duel.RemoveCard(L.MonsterZone, fiends, 0, 5);
        _duel.AddCard(L.Grave, fiends, 0, 1, fiends.Position, fiends.Id);
        _ai.OnMove(fiends, 0, (int)L.MonsterZone, 0, (int)L.Grave);
        _duel.RemoveCard(L.MonsterZone, cap, 0, 1);
        _duel.AddCard(L.Extra, cap, 0, _duel.Fields[0].ExtraDeck.Count, cap.Position, cap.Id);
        _ai.OnMove(cap, 0, (int)L.MonsterZone, 0, (int)L.Extra);
        _duel.RemoveCard(L.Hand, boss, 0, 0);
        _duel.AddCard(L.MonsterZone, boss, 0, 0, boss.Position, boss.Id);
        _ai.OnMove(boss, 0, (int)L.Hand, 0, (int)L.MonsterZone);
        Link(fiends, 1);
        _duel.SolvingChainIndex = 1;
        var spells = missing ? new[] { Matinee, Mala } : new[] { Matinee, Mala, Rehearsal };
        Check(Pick(HintMsg.Set, L.Deck, spells) == (droll || missing ? Matinee : Rehearsal),
            droll ? "Under Droll set Matinee directly"
                : missing ? "Fall back to the remaining live trap or spell offer"
                : "Set Rehearsal for more cards after Biancaviso");
        End();
    }

    private static void PreserveFlair()
    {
        Start();
        var matinee = Put(Matinee, L.SpellZone);
        Link(matinee);
        Put(Flair, L.MonsterZone);
        Resolve(false);
        var main = Offer();
        var link = _duel.Fields[0].ExtraDeck.First(c => c.Id == Kuriboh);
        link.ActionIndex[1] = 0;
        main.SpecialSummonableCards.Add(link);
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action != MainPhaseAction.MainAction.SpSummon,
            "Preserve a lone Flair when Linkuriboh is locked and there is no Tribute Summon");
    }

    private static void EndPhaseLimit(bool reverse)
    {
        Start();
        _duel.Phase = DuelPhase.End;
        _ai.OnNewPhase();
        int[] cards = { 14558127, 97268402, 73642296, Cappello, Cappello, Flair, Bianco, Bianco };
        var hand = cards.Select((id, i) => Put(id, L.Hand, i)).ToList();
        if (reverse)
            hand.Reverse();
        var discards = _ai.OnSelectCard(hand, 2, 2, HintMsg.Discard, false);
        Check(discards.Count == 2 && discards.Any(c => c.Id == Bianco) && discards.Any(c => c.Id == Cappello),
            "Discard duplicate starters at the hand limit and retain each distinct response");
    }

    private static void BackrowSpace()
    {
        Start();
        var cap = Put(Cappello, L.SpellZone);
        Link(cap);
        Resolve(false);
        _duel.RemoveCard(L.SpellZone, cap, 0, 0);
        _duel.AddCard(L.Extra, cap, 0, _duel.Fields[0].ExtraDeck.Count, cap.Position, cap.Id);
        _ai.OnMove(cap, 0, (int)L.SpellZone, 0, (int)L.Extra);
        var matinee = Put(Matinee, L.SpellZone, 1);
        Put(10045474, L.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        Put(24224830, L.SpellZone, 3).Position = (int)CardPosition.FaceDownDefence;
        Put(Soiree, L.SpellZone, 4).Position = (int)CardPosition.FaceDownDefence;
        var duplicate = Put(Matinee, L.Hand);
        var spare = Put(Cappello, L.Hand, 1);
        var main = Offer(duplicate, spare);
        main.ActivableDescs[0] = 0;
        var action = _ai.OnSelectIdleCmd(main);
        Check(action.Action != MainPhaseAction.MainAction.Activate,
            "Keep the last spell slot open after using Cappello with Matinee already live");
        var fiends = Put(Fiends, L.Grave);
        Check(_ai.OnSelectEffectYn(fiends, Fiends * 16),
            "Fiends can still supply an available Rehearsal or Malabarisme");
        var cards = File.ReadAllLines("Decks/AI_ClownCrew.ydk").SkipWhile(line => line != "#main").Skip(1)
            .TakeWhile(line => line != "#extra").Select(int.Parse).Where(id => id != Mala && id != Rehearsal).ToList();
        var bot = _duel.Fields[0];
        while (bot.Deck.Count > cards.Count)
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
        bot.SetInitialDeck(cards.Select(id => NamedCard.Get(id)));
        Check(!bot.HasInDeck(Mala) && !bot.HasInDeck(Rehearsal)
            && !_ai.OnSelectEffectYn(fiends, Fiends * 16),
            "Do not fill the last spell slot from Fiends without a live continuation");
        _duel.RemoveCard(L.SpellZone, matinee, 0, 1);
        main = Offer(duplicate);
        main.ActivableDescs[0] = 0;
        Check(_ai.OnSelectIdleCmd(main).Action == MainPhaseAction.MainAction.Activate,
            "Resume Matinee when the first copy leaves");
    }

    private static void SoireePreservesBoss()
    {
        Start();
        Put(Bianco, L.Hand);
        Put(Cappello, L.Hand, 1);
        Put(Bianco, L.MonsterZone);
        var grave = Put(Soiree, L.Grave);
        Check(!_ai.OnSelectEffectYn(grave, Soiree * 16 + 1),
            "Decline an immediate Tribute Summon paid only by the live Biancaviso");
        Put(Flair, L.MonsterZone, 1);
        Check(_ai.OnSelectEffectYn(grave, Soiree * 16 + 1),
            "Allow a one-release Biancaviso after a Ritual monster becomes available");
    }

    private static void NewFaceTargets()
    {
        Start();
        const int newFace = 6547248;
        var trap = Put(newFace, L.SpellZone);
        var own = Put(Mala, L.SpellZone, 1);
        own.Position = (int)CardPosition.FaceDownDefence;
        var boss = Put(Bianco, L.MonsterZone);
        _ai.OnMove(boss, 0, (int)L.Hand, 0, (int)L.MonsterZone);
        Check(!_ai.OnSelectEffectYn(trap, newFace * 16 + 1),
            "Do not destroy our own set Malabarisme after a Tribute Summon");
        Check(!_ai.OnSelectEffectYn(trap, 0),
            "A zero-description trigger on face-up New Face still needs an enemy target");
        var enemy = Put(Matinee, L.SpellZone, 0, 1);
        var protector = Put(41721210, L.MonsterZone, 0, 1);
        Check(!_ai.OnSelectEffectYn(trap, newFace * 16 + 1),
            "Respect Dark Magician the Dragon Knight's protection of the opponent's spells");
        typeof(ClientCard).GetProperty("Disabled").SetValue(protector, 1);
        Check(_ai.OnSelectEffectYn(trap, newFace * 16 + 1),
            "Use the destruction effect when that protection is disabled");
        Link(trap, 1);
        Check(_ai.OnSelectCard(new[] { own, enemy }, 1, 2, HintMsg.Destroy, false).Single() == enemy,
            "Take only the opposing target when the prompt allows a second destruction");
        End();
    }

    private static void FlairReserve(int remaining)
    {
        Start();
        _duel.Turn = 9;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var bot = _duel.Fields[0];
        while (bot.Deck.Count > remaining)
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
        bot.SetInitialDeck(new[] { Rehearsal, Mala }.Take(remaining).Select(id => NamedCard.Get(id)));
        var flair = Put(Flair, L.Hand);
        Put(10045474, L.Hand, 1);
        Check(_ai.OnSelectEffectYn(flair, Flair * 16) == (remaining > 1),
            "Reserve the next draw on the fallback Flair search with " + remaining + " left");

        var menu = Offer(flair);
        var action = _ai.OnSelectIdleCmd(menu);
        Check((action.Action == MainPhaseAction.MainAction.Activate) == (remaining > 1),
            "Apply the draw reserve to the live Flair menu with " + remaining + " left");
        Check(bot.Deck.Count == remaining && bot.Hand.Contains(flair),
            "Evaluating Flair leaves the actual deck and hand intact");
        _duel.RemoveCard(L.Hand, flair, 0, flair.Sequence);
        _duel.AddCard(L.Grave, flair, 0, 0, flair.Position, flair.Id);
        Put(Bianco, L.MonsterZone, 0, 1);
        Check(_ai.OnSelectEffectYn(flair, Flair * 16 + 1),
            "The release trigger stays available without searching the Deck");
    }

    private static void MatineeDraw(int remaining, int second, int description, bool expected)
    {
        Start();
        _duel.Turn = 9;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var bot = _duel.Fields[0];
        while (bot.Deck.Count > remaining)
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
        bot.SetInitialDeck(new[] { Flair, Mala, Rehearsal }.Take(remaining).Select(id => NamedCard.Get(id)));
        var matinee = Put(Matinee, L.SpellZone);
        if (description == Matinee * 16)
        {
            Check(_ai.OnSelectEffectYn(matinee, description), "Keep the Main Phase recruit at one card");
            return;
        }

        // Two releases of the same kind draw one. Record actual moves after the tribute prompt.
        var meteor = Put(Meteor, L.MonsterZone);
        var other = Put(second == 0 ? Meteor : second, L.MonsterZone, 1);
        var pair = new[] { meteor, other };
        meteor.OpParam1 = other.OpParam1 = 1;
        // Zero models a release observed without the preceding selection callback.
        if (second != 0)
            Check(_ai.OnSelectTribute(pair, 2, 2, HintMsg.Release, false).Count == 2,
                "Record both tributes before the End Phase");
        foreach (var card in pair)
        {
            _duel.RemoveCard(L.MonsterZone, card, 0, card.Sequence);
            _duel.AddCard(L.Grave, card, 0, bot.Graveyard.Count, card.Position, card.Id);
            _ai.OnMove(card, 0, (int)L.MonsterZone, 0, (int)L.Grave);
        }
        _duel.Phase = DuelPhase.End;
        _ai.OnNewPhase();
        Check(_ai.OnSelectEffectYn(matinee, description) == expected,
            "Reserve the next draw with deck " + remaining + ", second " + second + ", desc " + description);
    }

    private static void LinkuribohDraw(int remaining, bool activate, bool negated)
    {
        Start();
        _duel.Player = 1;
        _duel.Turn = 8;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        var bot = _duel.Fields[0];
        while (bot.Deck.Count > remaining)
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
        bot.SetInitialDeck(new[] { Flair, Mala, Rehearsal }.Take(remaining).Select(id => NamedCard.Get(id)));
        var matinee = Put(Matinee, L.SpellZone);
        var meteor = Put(Meteor, L.MonsterZone);
        meteor.OpParam1 = 1;
        Check(_ai.OnSelectTribute(new[] { meteor }, 1, 1, HintMsg.Release, false).Single() == meteor,
            "Track a Synchro tribute before the attack");
        _duel.RemoveCard(L.MonsterZone, meteor, 0, meteor.Sequence);
        _duel.AddCard(L.Grave, meteor, 0, 0, meteor.Position, meteor.Id);
        _ai.OnMove(meteor, 0, (int)L.MonsterZone, 0, (int)L.Grave);
        _duel.Phase = DuelPhase.BattleStep;
        _ai.OnNewPhase();
        var link = Put(Kuriboh, L.MonsterZone, 5);
        if (activate) _duel.Fields[1].BattlingMonster = Put(Bianco, L.MonsterZone, 0, 1);
        Check(_ai.OnSelectEffectYn(link, 0) == activate, "Linkuriboh needs an incoming attack");
        if (activate) Link(link, -Kuriboh * 16);
        // Linkuriboh releases itself without a selection prompt. A Link
        // leaving for another reason must not add a second tribute type.
        _duel.RemoveCard(L.MonsterZone, link, 0, link.Sequence);
        _duel.AddCard(L.Grave, link, 0, 1, link.Position, link.Id);
        _ai.OnMove(link, 0, (int)L.MonsterZone, 0, (int)L.Grave);
        if (activate) Resolve(negated);
        _duel.Phase = DuelPhase.End;
        _ai.OnNewPhase();
        Check(_ai.OnSelectEffectYn(matinee, Matinee * 16 + 1) == (!activate || remaining > 2),
            "Count the paid Linkuriboh even through negation, remaining " + remaining
                + ", activated " + activate + ", negated " + negated);
    }

    private static void MatineeEndSet(bool useful, int hint)
    {
        Start();
        _duel.Phase = DuelPhase.End;
        _ai.OnNewPhase();
        var matinee = Put(Matinee, L.SpellZone);
        Put(10045474, L.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        Put(24224830, L.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        Put(Soiree, L.SpellZone, 3).Position = (int)CardPosition.FaceDownDefence;
        var duplicate = Put(Matinee, L.Hand);
        var other = Put(useful ? 41420027 : Cappello, L.Hand, 1);
        Link(matinee, 1);
        _duel.SolvingChainIndex = 1;
        Check(_ai.OnSelectYesNo(Matinee * 16 + 2) == useful,
            "Reserve the final Matinee set for a useful spell or trap, useful " + useful);
        if (useful)
            Check(_ai.OnSelectCard(new[] { duplicate, other }, 1, 1, hint, false).Single() == other,
                "Set Solemn Judgment over duplicate Matinee with hint " + hint);
        End();
    }

    private static void FiendsReturn(bool reverse)
    {
        Start();
        Put(Matinee, L.SpellZone);
        Put(10045474, L.SpellZone, 1).Position = (int)CardPosition.FaceDownDefence;
        Put(24224830, L.SpellZone, 2).Position = (int)CardPosition.FaceDownDefence;
        Put(Soiree, L.SpellZone, 3).Position = (int)CardPosition.FaceDownDefence;
        var fiends = Put(Fiends, L.Grave);
        Put(10443957, L.MonsterZone, 0, 1);
        var cards = File.ReadAllLines("Decks/AI_ClownCrew.ydk").SkipWhile(line => line != "#main").Skip(1)
            .TakeWhile(line => line != "#extra").Select(int.Parse).Where(id => id != Mala && id != Rehearsal).ToList();
        var bot = _duel.Fields[0];
        while (bot.Deck.Count > cards.Count)
            bot.Deck.RemoveAt(bot.Deck.Count - 1);
        bot.SetInitialDeck(cards.Select(id => NamedCard.Get(id)));
        Check(_ai.OnSelectEffectYn(fiends, Fiends * 16), "Keep Fiends live against an opposing Xyz");
        Link(fiends);
        int[] options = { Fiends * 16 + 1, Fiends * 16 + 2 };
        if (reverse) Array.Reverse(options);
        Check(_ai.OnSelectOption(options) == (reverse ? 1 : 0),
            "Return the opposing Xyz instead of setting a duplicate Matinee, reversed " + reverse);
        End();
    }

    private static void NewFaceOtherEffects()
    {
        Start();
        const int newFace = 6547248;
        var trap = Put(newFace, L.Grave);
        Check(_ai.OnSelectEffectYn(trap, newFace * 16 + 2), "Place New Face from the grave without an enemy target");
        _duel.RemoveCard(L.Grave, trap, 0, 0);
        _duel.AddCard(L.SpellZone, trap, 0, 0, trap.Position, trap.Id);
        _ai.OnMove(trap, 0, (int)L.Grave, 0, (int)L.SpellZone);
        Put(Rehearsal, L.Grave);
        Put(Mala, L.Grave, 1);
        Put(Bianco, L.Grave, 2);
        _duel.Turn = 2;
        _duel.Player = 1;
        _duel.Phase = DuelPhase.Standby;
        _ai.OnNewTurn();
        _ai.OnNewPhase();
        Check(_ai.OnSelectEffectYn(trap, newFace * 16), "Recycle three crew cards during Standby without an enemy spell");
    }

    public static void Main(string[] args)
    {
        Config.Load(new string[0]);
        NamedCardsManager.Init(args.Single());
        Start();
        var cuisine = Put(Cuisine,L.Hand);
        Check(_ai.OnSelectEffectYn(cuisine,Cuisine*16),"starter live");
        _duel.Player=1;
        Check(!_ai.OnSelectEffectYn(cuisine,Cuisine*16),"no opponent-turn giveaway");
        _duel.Player=0;
        var cake = _duel.Fields[0].ExtraDeck.First(c=>c.IsCode(Cake));
        _duel.Fields[0].ExtraDeck.Remove(cake);
        Check(!_ai.OnSelectEffectYn(cuisine,Cuisine*16),"no missing Couverture");
        _duel.Fields[0].ExtraDeck.Add(cake);
        Link(Card(Cuisine,L.SpellZone));
        _duel.SolvingChainIndex=1;
        var cook=Card(Cook,L.Deck);
        Check(_ai.OnSelectCard(new[]{cake,cook},1,1,Cuisine*16+2,false).Single()==cook,"own field");
        Check(_ai.OnSelectCard(new[]{cook,cake},1,1,Cuisine*16+3,false).Single()==cake,"opponent field");
        End();
        Check(_ai.OnSelectOption(new[]{Cook*16+4,Cook*16+3})==1,"reversed option");
        Link(Card(Mala,L.SpellZone));
        _duel.SolvingChainIndex=1;
        _duel.NegatedChainIndexList.Add(1);
        _ai.OnChainSolved(1);
        End();
        Check(_ai.OnSelectEffectYn(cuisine,Cuisine*16),"negated summon restriction");
        Link(Card(Mala,L.SpellZone));
        _duel.SolvingChainIndex=1;
        _ai.OnChainSolved(1);
        End();
        Check(!_ai.OnSelectEffectYn(cuisine,Cuisine*16),"Malabarisme lock");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(!_ai.OnSelectEffectYn(cuisine,Cuisine*16),"next turn still locked");
        _duel.Turn++;
        _ai.OnNewTurn();
        Check(_ai.OnSelectEffectYn(cuisine,Cuisine*16),"lock expired");
        Link(Card(Rehearsal,L.Grave),1);
        _duel.SolvingChainIndex=1;
        var d=Card(Diabolo,L.MonsterZone);
        var m=Card(Meteor,L.MonsterZone);
        d.OpParam1=5;
        m.OpParam1=4;
        Check(_ai.OnSelectSum(new[]{m,d},new ClientCard[0],1,0,0,HintMsg.Release,false).Single()==d,"Ritual release Diabolo");
        Check(_ai.OnSelectSum(new[]{m},new ClientCard[0],1,0,0,HintMsg.Release,false).Single()==m,"fallback release");
        End();
        Start();
        var scale=Put(Cook,L.SpellZone);
        Check(!_ai.OnSelectEffectYn(scale,Cook*16),"no ritual");
        Put(Flair,L.MonsterZone);
        Check(_ai.OnSelectEffectYn(scale,Cook*16),"revive");
        Start();
        const int soiree = 70058649, bianco = 82159583, matinee = 57847269, fiends = 91237821;
        var trap = Put(soiree, L.SpellZone);
        _duel.Player = 1;
        _duel.Phase = DuelPhase.Draw;
        Check(!_ai.OnSelectEffectYn(trap, soiree * 16), "Preserve set Soiree during opponent draw");
        _duel.Phase = DuelPhase.Standby;
        Check(!_ai.OnSelectEffectYn(trap, soiree * 16), "Preserve set Soiree during standby");
        Link(Card(12580477, L.SpellZone, 1));
        _duel.LastChainTargets.Add(trap);
        Check(_ai.OnSelectEffectYn(trap, soiree * 16), "Use Soiree if targeted even before Main Phase");
        _duel.LastChainTargets.Clear();
        End();
        _duel.Phase = DuelPhase.Main1;
        Check(_ai.OnSelectEffectYn(trap, soiree * 16), "Soiree is live during Main Phase");
        Check(!_ai.OnSelectEffectYn(Card(soiree, L.Grave), soiree * 16 + 1), "No unsupported tribute");
        Put(bianco, L.Hand);
        Check(_ai.OnSelectEffectYn(Card(soiree,L.Grave), soiree * 16 + 1), "Soiree grave summons Biancaviso");
        Start();
        var flair = Put(Flair, L.Hand);
        var veiler = Put(97268402, L.Hand);
        Link(Card(Rehearsal, L.SpellZone));
        Check(_ai.OnSelectCard(new[] { flair, veiler }, 1, 1, HintMsg.Release, false).Single() == veiler,
            "Keep the Ritual when a spare monster can pay");
        Check(_ai.OnSelectCard(new[] { flair }, 1, 1, HintMsg.Release, false).Single() == flair,
            "Keep the one-monster route available");
        var xyz = Put(fiends, L.MonsterZone);
        Check(_ai.OnSelectCard(new[] { flair, veiler, xyz }, 1, 1, HintMsg.Release, false).Single() == xyz,
            "Fiends trigger beats spare hand cost");
        End();
        Start();
        Put(bianco, L.MonsterZone);
        Put(Flair, L.Grave);
        Put(Rehearsal, L.Grave);
        Link(Card(Meteor, L.Grave));
        Check(Pick(HintMsg.AddToHand, L.Grave, Mala, Flair) == Flair, "Meteor returns lost Ritual");
        End();
        Put(Flair, L.Hand);
        Link(Card(Meteor, L.Grave));
        Check(Pick(HintMsg.AddToHand, L.Grave, Flair, Mala) == Mala, "Recover Malabarisme with Ritual already available");
        End();
        Put(Diabolo, L.Grave);
        Put(soiree, L.SpellZone);
        Put(fiends, L.MonsterZone, 1);
        Link(Card(matinee, L.SpellZone));
        Check(Pick(HintMsg.SpSummon, L.Extra, Diabolo, Meteor) == Meteor, "Already set Soiree and Fiends enable Meteor");
        End();
        Check(!_ai.OnSelectEffectYn(Card(Rehearsal, L.Grave), Rehearsal * 16 + 1),
            "Do not treat Rank as Ritual material");
        Put(Meteor, L.MonsterZone, 2);
        Check(!_ai.OnSelectEffectYn(Card(Rehearsal, L.Grave), Rehearsal * 16 + 1),
            "Keep Meteor for the next tribute with Soiree already set");
        Put(Diabolo, L.MonsterZone, 3);
        Check(_ai.OnSelectEffectYn(Card(Rehearsal, L.Grave), Rehearsal * 16 + 1),
            "Ritual is useful with Diabolo available");
        MeteorRecovery(false, false);
        MeteorRecovery(true, false);
        MeteorRecovery(true, true);
        Combat(false, false, false, false);
        Combat(false, false, false, true);
        Combat(false, false, true, true);
        Combat(true, false, false, false);
        Combat(true, false, true, false);
        Combat(true, true, false, false);
        ResponseWindow(false);
        ResponseWindow(true);
        DelayedRecovery();
        MalabarismeRecovery(55410871, false, false, false);
        MalabarismeRecovery(51788412, false, false, false);
        MalabarismeRecovery(55410871, true, false, false);
        MalabarismeRecovery(46986414, false, false, false);
        MalabarismeRecovery(46986414, false, false, true);
        MalabarismeRecovery(46986414, false, true, true);
        BiancavisoRefill(false, false);
        BiancavisoRefill(true, false);
        BiancavisoRefill(false, true);
        EndPhaseLimit(false);
        EndPhaseLimit(true);
        PreserveFlair();
        FlairReserve(1);
        FlairReserve(2);
        BackrowSpace();
        SoireePreservesBoss();
        NewFaceTargets();
        LinkuribohDraw(2, true, false);
        LinkuribohDraw(2, true, true);
        LinkuribohDraw(3, true, false);
        LinkuribohDraw(2, false, false);
        MatineeEndSet(false, HintMsg.Set);
        MatineeEndSet(true, HintMsg.Set);
        MatineeEndSet(true, 0);
        FiendsReturn(false);
        FiendsReturn(true);
        NewFaceOtherEffects();
        MatineeDraw(2, Diabolo, Matinee * 16 + 1, false);
        MatineeDraw(2, Diabolo, 0, false);
        MatineeDraw(3, Diabolo, Matinee * 16 + 1, true);
        MatineeDraw(3, Diabolo, 0, true);
        MatineeDraw(2, Meteor, Matinee * 16 + 1, true);
        MatineeDraw(1, 0, Matinee * 16 + 1, false);
        MatineeDraw(1, 0, 0, false);
        MatineeDraw(1, 0, Matinee * 16, true);
        TributeChoices();
        DescriptionBoundary(Matinee, 0, false);
        DescriptionBoundary(Matinee, Matinee * 16, true);
        DescriptionBoundary(Soiree, Soiree * 16, true);
        CompareStarters(false);
        CompareStarters(true);
        Console.WriteLine("Passed " + _checks);
    }
}
